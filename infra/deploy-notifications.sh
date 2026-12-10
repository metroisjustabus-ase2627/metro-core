#!/usr/bin/env bash
# Release of the Metro.Notifications service on the Production VM (SUB-T03 deployment, CON-CI-04, NFR-AV-01).
#
#   bash deploy-notifications.sh <40-char-commit-sha>
#
# Run from the app directory (default /opt/metro-core) that holds docker-compose.prod.yml and .env.prod.
# cd-prod.yml calls it BEFORE deploy-bluegreen.sh, with the same SHA, so the API and the notification
# service of one release come from the same commit.
#
# Rules:
#   - RabbitMQ and PostgreSQL are started if needed but never restarted by a release (--no-recreate);
#   - the new notifications container must report "Healthy" and the exact SHA on /health;
#   - otherwise the previous version is started again (or the service is stopped if there was none)
#     and the script exits non-zero, so the API release does not start.
# Notifications runs as one container (not Blue-Green): it is a queue consumer, and while it restarts the
# events wait in RabbitMQ (durable queue), so no event is lost (NFR-AV-01, NFR-REL-03).
# The tag is stored in slots.env (NOTIFICATIONS_TAG) next to the Blue-Green tags.

set -euo pipefail

APP_DIR="${APP_DIR:-/opt/metro-core}"
NOTIFICATIONS_HOST_PORT="${NOTIFICATIONS_HOST_PORT:-8090}"
HEALTH_TRIES="${HEALTH_TRIES:-24}"   # 24 x 5 s = 2 min
cd "$APP_DIR"

COMPOSE=(docker compose -f docker-compose.prod.yml --env-file .env.prod --env-file slots.env)
URL="http://127.0.0.1:$NOTIFICATIONS_HOST_PORT/health"

log() { echo "[notifications] $*"; }
fail() { echo "::error::[notifications] $*" >&2; exit 1; }

check_health() {
  local sha="$1" tries="$2" body=""
  for _ in $(seq 1 "$tries"); do
    body=$(curl -fsS --max-time 5 "$URL" 2>/dev/null || true)
    if echo "$body" | grep -q '"status":"Healthy"' && echo "$body" | grep -q "\"version\":\"$sha\""; then
      log "OK $URL -> $body"
      return 0
    fi
    sleep 5
  done
  log "FAILED $URL -> ${body:-no answer}"
  return 1
}

set_tag() { sed -i "s/^NOTIFICATIONS_TAG=.*/NOTIFICATIONS_TAG=$1/" slots.env; }

IMAGE_TAG="${1:-}"
[[ "$IMAGE_TAG" =~ ^[0-9a-f]{40}$ ]] || fail "usage: deploy-notifications.sh <40-char-sha>"
[ -f .env.prod ] || fail "missing $APP_DIR/.env.prod"

# slots.env is shared with deploy-bluegreen.sh: create it with all keys, or add the missing key.
[ -f slots.env ] || printf 'BLUE_TAG=none\nGREEN_TAG=none\nNOTIFICATIONS_TAG=none\n' > slots.env
grep -q '^NOTIFICATIONS_TAG=' slots.env || echo 'NOTIFICATIONS_TAG=none' >> slots.env

PREVIOUS="$(grep '^NOTIFICATIONS_TAG=' slots.env | cut -d= -f2)"
log "previous version: $PREVIOUS, new version: $IMAGE_TAG"
set_tag "$IMAGE_TAG"

# Every step must succeed; any failure goes to the rollback below (with set -e a failed "up" used to exit
# before the rollback, a defect found by the live Blue-Green demo on 9 Dec 2026 in deploy-bluegreen.sh).
release_ok() {
  "${COMPOSE[@]}" pull notifications rabbitmq &&
  "${COMPOSE[@]}" up -d --no-recreate postgres &&
  "${COMPOSE[@]}" up -d --no-recreate --wait rabbitmq &&
  "${COMPOSE[@]}" up -d --no-deps --force-recreate notifications &&
  check_health "$IMAGE_TAG" "$HEALTH_TRIES"
}

if release_ok; then
  log "release $IMAGE_TAG live"
  exit 0
fi

docker logs --tail 50 metro-prod-notifications || true
if [ "$PREVIOUS" != "none" ] && [ "$PREVIOUS" != "$IMAGE_TAG" ]; then
  log "Rolling back: starting previous version $PREVIOUS"
  set_tag "$PREVIOUS"
  "${COMPOSE[@]}" up -d --no-deps --force-recreate notifications
  check_health "$PREVIOUS" "$HEALTH_TRIES" || log "previous version is not healthy either, check the logs"
else
  log "Rolling back: no previous version, stopping the service"
  set_tag none
  "${COMPOSE[@]}" stop notifications || true
fi
fail "release $IMAGE_TAG failed its health/SHA check"
