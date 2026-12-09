#!/usr/bin/env bash
# Offline test of infra/deploy-notifications.sh (SUB-T03 deployment, CON-CI-04, NFR-AV-01).
# Docker and curl are stubs, so it runs without containers. Live check: runbook §5.
#
#   bash tests/infra/notifications_deploy_test.sh

set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
SCRIPT="$ROOT/infra/deploy-notifications.sh"
SHA1=1111111111111111111111111111111111111111
SHA2=2222222222222222222222222222222222222222
PASS=0; FAILS=0

setup() {
  WORK="$(mktemp -d)"; BIN="$WORK/bin"; mkdir -p "$BIN" "$WORK/app"
  printf 'POSTGRES_PASSWORD=x\nJWT_KEY=y\nRABBITMQ_PASSWORD=z\n' > "$WORK/app/.env.prod"
  : > "$WORK/docker.log"
  # docker stub: records calls; when notifications is (re)created, the "running" version becomes the tag in slots.env.
  cat > "$BIN/docker" <<EOF2
#!/usr/bin/env bash
echo "docker \$*" >> "$WORK/docker.log"
if [ -f "$WORK/fail_up" ] && echo "\$*" | grep -q "force-recreate notifications" && grep -qx "NOTIFICATIONS_TAG=$SHA2" "$WORK/app/slots.env"; then exit 1; fi
if echo "\$*" | grep -q "force-recreate notifications"; then
  grep '^NOTIFICATIONS_TAG=' "$WORK/app/slots.env" | cut -d= -f2 > "$WORK/running"
fi
exit 0
EOF2
  # curl stub: the service answers Healthy with the running version, unless that version is listed in $WORK/broken.
  cat > "$BIN/curl" <<EOF2
#!/usr/bin/env bash
v="\$(cat "$WORK/running" 2>/dev/null || echo none)"
if grep -qx "\$v" "$WORK/broken" 2>/dev/null; then echo '{"status":"Unhealthy"}'; exit 0; fi
echo "{\"status\":\"Healthy\",\"service\":\"metro-notifications\",\"version\":\"\$v\"}"
EOF2
  : > "$WORK/broken"
  chmod +x "$BIN/docker" "$BIN/curl"
}
run() { (cd "$WORK/app" && PATH="$BIN:$PATH" APP_DIR="$WORK/app" HEALTH_TRIES=1 bash "$SCRIPT" "$@") > "$WORK/out.log" 2>&1; }
sleep() { :; }; export -f sleep
check() { if eval "$2"; then PASS=$((PASS+1)); echo "  ok   $1"; else FAILS=$((FAILS+1)); echo "  FAIL $1"; cat "$WORK/out.log"; fi; }

echo "N1 first release creates slots.env with all three tags and starts RabbitMQ first"
setup
run "$SHA1" && rc=0 || rc=$?
check "exit 0" '[ $rc -eq 0 ]'
check "NOTIFICATIONS_TAG = SHA1" 'grep -qx "NOTIFICATIONS_TAG=$SHA1" $WORK/app/slots.env'
check "BLUE_TAG and GREEN_TAG kept for Blue-Green" 'grep -qx "BLUE_TAG=none" $WORK/app/slots.env && grep -qx "GREEN_TAG=none" $WORK/app/slots.env'
check "rabbitmq started before notifications" '[ "$(grep -n "rabbitmq" $WORK/docker.log | head -1 | cut -d: -f1)" -lt "$(grep -n "force-recreate notifications" $WORK/docker.log | head -1 | cut -d: -f1)" ]'
check "database never recreated" 'grep -q "up -d --no-recreate postgres" $WORK/docker.log && ! grep -q "force-recreate postgres" $WORK/docker.log'

echo "N2 healthy new release replaces the old one"
run "$SHA2" && rc=0 || rc=$?
check "exit 0" '[ $rc -eq 0 ]'
check "NOTIFICATIONS_TAG = SHA2" 'grep -qx "NOTIFICATIONS_TAG=$SHA2" $WORK/app/slots.env'

echo "N3 broken release: previous version restored, job fails"
setup; run "$SHA1" || true; echo "$SHA2" > "$WORK/broken"
run "$SHA2" && rc=0 || rc=$?
check "exit non-zero" '[ $rc -ne 0 ]'
check "NOTIFICATIONS_TAG back to SHA1" 'grep -qx "NOTIFICATIONS_TAG=$SHA1" $WORK/app/slots.env'
check "SHA1 running again" '[ "$(cat $WORK/running)" = "$SHA1" ]'
check "log says Rolling back" 'grep -q "Rolling back" $WORK/out.log'

echo "N4 broken first release: service stopped, job fails"
setup; echo "$SHA1" > "$WORK/broken"
run "$SHA1" && rc=0 || rc=$?
check "exit non-zero" '[ $rc -ne 0 ]'
check "notifications stopped" 'grep -q "stop notifications" $WORK/docker.log'
check "tag not recorded" '! grep -qx "NOTIFICATIONS_TAG=$SHA1" $WORK/app/slots.env'

echo "N5 existing Blue-Green slots.env is kept"
setup; printf 'BLUE_TAG=%s\nGREEN_TAG=none\n' "$SHA1" > "$WORK/app/slots.env"
run "$SHA2" && rc=0 || rc=$?
check "exit 0" '[ $rc -eq 0 ]'
check "BLUE_TAG untouched" 'grep -qx "BLUE_TAG=$SHA1" $WORK/app/slots.env'
check "NOTIFICATIONS_TAG added" 'grep -qx "NOTIFICATIONS_TAG=$SHA2" $WORK/app/slots.env'

echo "N6 input hardening: non-SHA tag refused before any docker call"
setup
run "latest; rm -rf /" && rc=0 || rc=$?
check "exit non-zero" '[ $rc -ne 0 ]'
check "docker never called" '[ ! -s $WORK/docker.log ]'

echo "N7 container of the new version cannot start: previous version restored"
setup; run "$SHA1" || true; touch "$WORK/fail_up"
run "$SHA2" && rc=0 || rc=$?
check "exit non-zero" '[ $rc -ne 0 ]'
check "NOTIFICATIONS_TAG back to SHA1" 'grep -qx "NOTIFICATIONS_TAG=$SHA1" $WORK/app/slots.env'
check "log says Rolling back" 'grep -q "Rolling back" $WORK/out.log'

echo "Result: $PASS passed, $FAILS failed"
[ "$FAILS" -eq 0 ]
