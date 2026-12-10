#!/usr/bin/env bash
# Blue-Green release of metro-core on the Production VM (CON-DEP-04, CON-CI-04, ADR-004, PLT-T04, PLT-S2).
#
#   bash deploy-bluegreen.sh <40-char-commit-sha>   start the SHA in the inactive slot, check it, then switch the proxy
#   bash deploy-bluegreen.sh --rollback             switch the proxy back to the other (warm) slot
#
# Run from the app directory (default /opt/metro-core) that holds docker-compose.prod.yml, .env.prod,
# api.conf.template and this script. cd-prod.yml copies the files there and calls it.
#
# Rules (PLT-S2):
#   - live traffic never goes to a slot that failed /health or reports another SHA;
#   - on failure the new slot is stopped, the old slot keeps serving, and the script exits non-zero;
#   - the previous slot stays running (warm) for an instant --rollback.
# Both slots share one PostgreSQL database, so a release must keep its schema changes backward compatible
# with the previous release (expand first, remove later).

set -euo pipefail

APP_DIR="${APP_DIR:-/opt/metro-core}"
API_HOST_PORT="${API_HOST_PORT:-8080}"
HEALTH_TRIES="${HEALTH_TRIES:-24}"   # 24 x 5 s = 2 min for a slot to become healthy
cd "$APP_DIR"

COMPOSE=(docker compose -f docker-compose.prod.yml --env-file .env.prod --env-file slots.env)

log() { echo "[blue-green] $*"; }
fail() { echo "::error::[blue-green] $*" >&2; exit 1; }

slot_port() { if [ "$1" = "blue" ]; then echo 8081; else echo 8082; fi; }
other_slot() { if [ "$1" = "blue" ]; then echo green; else echo blue; fi; }

# Healthy + reports exactly the expected SHA (NFR-OBS-01 version check).
check_health() {
  local url="$1" sha="$2" tries="$3" body=""
  for _ in $(seq 1 "$tries"); do
    body=$(curl -fsS --max-time 5 "$url" 2>/dev/null || true)
    if echo "$body" | grep -q '"status":"Healthy"' && echo "$body" | grep -q "\"version\":\"$sha\""; then
      log "OK $url -> $body"
      return 0
    fi
    sleep 5
  done
  log "FAILED $url -> ${body:-no answer}"
  return 1
}

# Write the proxy config for a slot and load it (start the proxy if it is not running yet).
point_proxy_to() {
  local slot="$1"
  mkdir -p nginx
  sed "s/__SLOT__/$slot/g" api.conf.template > nginx/api.conf.new
  # Write in place, never mv: the proxy bind-mounts this single file, and Docker keeps the old
  # inode, so a replaced file is invisible to the running Nginx (F14, found by the 10 Dec release).
  cat nginx/api.conf.new > nginx/api.conf
  rm -f nginx/api.conf.new
  if [ "$(docker inspect -f '{{.State.Running}}' metro-prod-proxy 2>/dev/null || echo false)" = "true" ]; then
    docker exec metro-prod-proxy nginx -t
    docker exec metro-prod-proxy nginx -s reload
  else
    "${COMPOSE[@]}" up -d --no-deps proxy
  fi
  log "proxy now points to slot '$slot'"
}

[ -f .env.prod ] || fail "missing $APP_DIR/.env.prod"
[ -f api.conf.template ] || fail "missing $APP_DIR/api.conf.template"
[ -f slots.env ] || printf 'BLUE_TAG=none\nGREEN_TAG=none\n' > slots.env

ACTIVE="$(cat active_slot 2>/dev/null || echo none)"

# ---------- Manual rollback: switch back to the warm slot ----------
if [ "${1:-}" = "--rollback" ]; then
  [ "$ACTIVE" != "none" ] || fail "no active slot recorded, nothing to roll back"
  TARGET="$(other_slot "$ACTIVE")"
  # shellcheck disable=SC1091
  TARGET_TAG="$(. ./slots.env; if [ "$TARGET" = "blue" ]; then echo "$BLUE_TAG"; else echo "$GREEN_TAG"; fi)"
  [ "$TARGET_TAG" != "none" ] || fail "slot '$TARGET' has never been deployed"
  check_health "http://127.0.0.1:$(slot_port "$TARGET")/health" "$TARGET_TAG" 3 \
    || fail "slot '$TARGET' ($TARGET_TAG) is not healthy, staying on '$ACTIVE'"
  point_proxy_to "$TARGET"
  echo "$TARGET" > active_slot
  log "rolled back: live traffic on '$TARGET' ($TARGET_TAG)"
  exit 0
fi

# ---------- Release ----------
IMAGE_TAG="${1:-}"
[[ "$IMAGE_TAG" =~ ^[0-9a-f]{40}$ ]] || fail "usage: deploy-bluegreen.sh <40-char-sha> | --rollback"

if [ "$ACTIVE" = "none" ]; then TARGET=blue; else TARGET="$(other_slot "$ACTIVE")"; fi
TARGET_PORT="$(slot_port "$TARGET")"
log "active slot: $ACTIVE, new release $IMAGE_TAG goes to slot: $TARGET (localhost:$TARGET_PORT)"

# Record the new tag for the target slot, keep the other one.
cp slots.env slots.env.bak
if [ "$TARGET" = "blue" ]; then
  sed -i "s/^BLUE_TAG=.*/BLUE_TAG=$IMAGE_TAG/" slots.env
else
  sed -i "s/^GREEN_TAG=.*/GREEN_TAG=$IMAGE_TAG/" slots.env
fi

# Any failure before the switch (image pull, container start, health/SHA) ends here:
# the new slot is stopped, the tags are restored, the proxy is not touched.
abort_release() {
  log "Rolling back: stopping slot '$TARGET', live traffic stays on '$ACTIVE' ($1)"
  docker logs --tail 50 "metro-prod-api-$TARGET" || true
  "${COMPOSE[@]}" stop "api-$TARGET" || true
  mv slots.env.bak slots.env
  fail "release $IMAGE_TAG failed in slot '$TARGET': $1"
}

"${COMPOSE[@]}" pull "api-$TARGET" || abort_release "image pull failed"
# --no-recreate: never restart the shared database during a release.
"${COMPOSE[@]}" up -d --no-recreate postgres || abort_release "database did not start"
# Found live on 9 Dec 2026: if the container cannot even start (port taken), "up" fails; with set -e the
# script used to exit here without the rollback steps, leaving slots.env with the failed tag.
"${COMPOSE[@]}" up -d --no-deps --force-recreate "api-$TARGET" || abort_release "container did not start"

check_health "http://127.0.0.1:$TARGET_PORT/health" "$IMAGE_TAG" "$HEALTH_TRIES" \
  || abort_release "health/SHA check failed"

# One-time migration from the old single-container layout: it holds the public port the proxy needs.
if docker inspect metro-prod-api >/dev/null 2>&1; then
  log "removing old single-slot container metro-prod-api (one-time migration to Blue-Green)"
  docker rm -f metro-prod-api
fi

point_proxy_to "$TARGET"

# Smoke check through the public entry point.
if ! check_health "http://127.0.0.1:$API_HOST_PORT/health" "$IMAGE_TAG" 6; then
  if [ "$ACTIVE" != "none" ]; then
    log "Rolling back: proxy check failed, switching back to '$ACTIVE'"
    point_proxy_to "$ACTIVE"
  fi
  mv slots.env.bak slots.env
  fail "public /health did not report $IMAGE_TAG after the switch"
fi

echo "$TARGET" > active_slot
rm -f slots.env.bak
log "release $IMAGE_TAG live on slot '$TARGET'; previous slot '$ACTIVE' kept warm for --rollback"
