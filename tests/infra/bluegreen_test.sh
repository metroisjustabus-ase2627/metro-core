#!/usr/bin/env bash
# Offline test of infra/deploy-bluegreen.sh decision logic (PLT-S2, CON-CI-04, CON-DEP-04).
# Docker and curl are replaced by stubs, so it runs anywhere (CI, laptop) without containers.
# The live check on the Production VM is PLT-T07 (see validation.md).
#
#   bash tests/infra/bluegreen_test.sh

set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
SCRIPT="$ROOT/infra/deploy-bluegreen.sh"
TEMPLATE="$ROOT/infra/nginx/api.conf.template"
SHA1=1111111111111111111111111111111111111111
SHA2=2222222222222222222222222222222222222222
PASS=0; FAILS=0

setup() {
  WORK="$(mktemp -d)"; BIN="$WORK/bin"; mkdir -p "$BIN" "$WORK/app"
  cp "$TEMPLATE" "$WORK/app/api.conf.template"
  printf 'POSTGRES_PASSWORD=x\nJWT_KEY=y\n' > "$WORK/app/.env.prod"
  : > "$WORK/docker.log"
  # docker stub: records calls; "inspect" says the proxy is running once it was started.
  cat > "$BIN/docker" <<EOF
#!/usr/bin/env bash
echo "docker \$*" >> "$WORK/docker.log"
case "\$1" in
  inspect) if [ "\${@: -1}" = "metro-prod-proxy" ] && [ -f "$WORK/proxy_up" ]; then echo true; exit 0; fi; exit 1 ;;
  # Starting the proxy bind-mounts the single file nginx/api.conf: like Docker, the container keeps
  # that inode (hard link), so a file replaced with mv is NOT seen by the running proxy (F14).
  compose) if echo "\$*" | grep -q "up -d --no-deps proxy"; then touch "$WORK/proxy_up"; ln -f "$WORK/app/nginx/api.conf" "$WORK/mounted.conf"; fi
           # A slot whose container cannot start (e.g. its port is taken): "up" fails.
           if [ -f "$WORK/fail_up_green" ] && echo "\$*" | grep -q "force-recreate api-green"; then exit 1; fi ;;
esac
exit 0
EOF
  # curl stub: a slot answers with the SHA written in $WORK/health_<port>; "bad" = unhealthy.
  # Port 8080 (proxy) answers like the slot named in the file the proxy container has mounted.
  cat > "$BIN/curl" <<EOF
#!/usr/bin/env bash
url="\${@: -1}"; port="\$(echo "\$url" | sed -E 's#.*:([0-9]+)/.*#\1#')"
if [ "\$port" = "8080" ]; then
  slot="\$(grep -o 'metro-prod-api-[a-z]*' "$WORK/mounted.conf" | head -1 | sed 's/metro-prod-api-//')"
  [ "\$slot" = "blue" ] && port=8081 || port=8082
fi
f="$WORK/health_\$port"; [ -f "\$f" ] || exit 7
v="\$(cat "\$f")"; [ "\$v" = "bad" ] && { echo '{"status":"Unhealthy"}'; exit 0; }
echo "{\"status\":\"Healthy\",\"version\":\"\$v\"}"
EOF
  chmod +x "$BIN/docker" "$BIN/curl"
}
run() { (cd "$WORK/app" && PATH="$BIN:$PATH" APP_DIR="$WORK/app" HEALTH_TRIES=1 bash "$SCRIPT" "$@") > "$WORK/out.log" 2>&1; }
sleep() { :; }; export -f sleep
check() { if eval "$2"; then PASS=$((PASS+1)); echo "  ok   $1"; else FAILS=$((FAILS+1)); echo "  FAIL $1"; cat "$WORK/out.log"; fi; }

echo "T1 first release goes to blue and becomes live"
setup; echo "$SHA1" > "$WORK/health_8081"
run "$SHA1" && rc=0 || rc=$?
check "exit 0" '[ $rc -eq 0 ]'
check "active_slot = blue" '[ "$(cat $WORK/app/active_slot)" = blue ]'
check "proxy points to blue" 'grep -q "metro-prod-api-blue:8080" $WORK/app/nginx/api.conf'
check "BLUE_TAG = SHA1" 'grep -q "BLUE_TAG=$SHA1" $WORK/app/slots.env'

echo "T2 healthy second release goes to green, blue stays warm"
echo "$SHA2" > "$WORK/health_8082"
run "$SHA2" && rc=0 || rc=$?
check "exit 0" '[ $rc -eq 0 ]'
check "active_slot = green" '[ "$(cat $WORK/app/active_slot)" = green ]'
check "proxy points to green" 'grep -q "metro-prod-api-green:8080" $WORK/app/nginx/api.conf'
check "F14: running proxy sees green (file written in place, same inode)" 'grep -q "metro-prod-api-green:8080" $WORK/mounted.conf'
check "blue not stopped" '! grep -q "stop api-blue" $WORK/docker.log'

echo "T3 PLT-S2: broken release (unhealthy) never gets traffic"
setup; echo "$SHA1" > "$WORK/health_8081"; run "$SHA1"
echo bad > "$WORK/health_8082"
run "$SHA2" && rc=0 || rc=$?
check "exit non-zero" '[ $rc -ne 0 ]'
check "active_slot still blue" '[ "$(cat $WORK/app/active_slot)" = blue ]'
check "proxy still on blue" 'grep -q "metro-prod-api-blue:8080" $WORK/app/nginx/api.conf'
check "green stopped" 'grep -q "stop api-green" $WORK/docker.log'
check "GREEN_TAG not recorded" '! grep -q "GREEN_TAG=$SHA2" $WORK/app/slots.env'
check "log says Rolling back" 'grep -q "Rolling back" $WORK/out.log'

echo "T4 PLT-S2: release reporting the wrong SHA never gets traffic"
setup; echo "$SHA1" > "$WORK/health_8081"; run "$SHA1"
echo "$SHA1" > "$WORK/health_8082"   # green answers Healthy but with the old SHA
run "$SHA2" && rc=0 || rc=$?
check "exit non-zero" '[ $rc -ne 0 ]'
check "proxy still on blue" 'grep -q "metro-prod-api-blue:8080" $WORK/app/nginx/api.conf'

echo "T5 --rollback switches back to the warm slot"
setup; echo "$SHA1" > "$WORK/health_8081"; run "$SHA1"
echo "$SHA2" > "$WORK/health_8082"; run "$SHA2"
run --rollback && rc=0 || rc=$?
check "exit 0" '[ $rc -eq 0 ]'
check "active_slot = blue" '[ "$(cat $WORK/app/active_slot)" = blue ]'
check "proxy points to blue" 'grep -q "metro-prod-api-blue:8080" $WORK/app/nginx/api.conf'

echo "T6 input hardening: non-SHA tag is refused"
setup
run "latest; rm -rf /" && rc=0 || rc=$?
check "exit non-zero" '[ $rc -ne 0 ]'
check "docker never called" '[ ! -s $WORK/docker.log ]'

echo "T7 PLT-S2 (found live on 9 Dec): the new slot's container cannot start at all"
setup; echo "$SHA1" > "$WORK/health_8081"; run "$SHA1"
touch "$WORK/fail_up_green"
run "$SHA2" && rc=0 || rc=$?
check "exit non-zero" '[ $rc -ne 0 ]'
check "proxy still on blue" 'grep -q "metro-prod-api-blue:8080" $WORK/app/nginx/api.conf'
check "active_slot still blue" '[ "$(cat $WORK/app/active_slot)" = blue ]'
check "GREEN_TAG not recorded" '! grep -q "GREEN_TAG=$SHA2" $WORK/app/slots.env'
check "no leftover slots.env.bak" '[ ! -f $WORK/app/slots.env.bak ]'
check "log says Rolling back" 'grep -q "Rolling back" $WORK/out.log'

echo "Result: $PASS passed, $FAILS failed"
[ "$FAILS" -eq 0 ]
