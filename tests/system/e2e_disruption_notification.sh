#!/usr/bin/env bash
# System test on the deployed Dev stack (API + RabbitMQ + Metro.Notifications).
# Scenarios: SUB-S1 (staff disruption -> passenger notification across the application boundary, < 60 s, NFR-PERF-02),
#            SUB-S3 / NFR-AV-01 (notification service down: consultation still works, events wait in RabbitMQ and are
#            delivered after restart), FR-SUB-06 / NFR-REL-02 (each event gives exactly one notification).
#
# Run ON the Dev VM (it reads the seeded staff account from .env.dev and never prints it):
#   bash e2e_disruption_notification.sh            # normal flow only
#   bash e2e_disruption_notification.sh --fault    # normal flow + fault-isolation and recovery
# Needs curl and jq (installed by infra/bootstrap-vm.sh). Creates test data (2 stops, 1 line, 1 passenger) on Dev only.

set -euo pipefail

ENV_FILE="${ENV_FILE:-/opt/metro-core/.env.dev}"
API="${API:-http://127.0.0.1:8080}"
NOTIF="${NOTIF:-http://127.0.0.1:8090}"
NOTIF_CONTAINER="${NOTIF_CONTAINER:-metro-dev-notifications}"
WAIT_SECONDS="${WAIT_SECONDS:-60}"
FAULT=false; [ "${1:-}" = "--fault" ] && FAULT=true

PASS=0; FAIL=0
ok()   { PASS=$((PASS+1)); echo "  PASS $*"; }
bad()  { FAIL=$((FAIL+1)); echo "  FAIL $*"; }
step() { echo; echo "== $*"; }

env_value() { grep -E "^$1=" "$ENV_FILE" | tail -1 | cut -d= -f2-; }
STAFF_EMAIL="$(env_value SEED_STAFF_EMAIL)"; STAFF_EMAIL="${STAFF_EMAIL:-staff@metroisjustabus.local}"
STAFF_PASSWORD="$(env_value SEED_STAFF_PASSWORD)"
[ -n "$STAFF_PASSWORD" ] || { echo "SEED_STAFF_PASSWORD not found in $ENV_FILE"; exit 2; }

RUN="$(date +%s)"
http_code() { curl -s -o /dev/null -w '%{http_code}' --max-time 10 "$@"; }

login() { # email password -> access token
  curl -fsS --max-time 10 -H 'Content-Type: application/json' \
    -d "$(jq -n --arg e "$1" --arg p "$2" '{email:$e,password:$p}')" "$API/api/v1/login" | jq -r '.data.accessToken'
}

create() { # token path json -> id
  curl -fsS --max-time 10 -H "Authorization: Bearer $1" -H 'Content-Type: application/json' -d "$3" "$API$2" | jq -r '.data.id'
}

disruption() { # token line correlation-id description -> http code
  local now end
  now="$(date -u +%Y-%m-%dT%H:%M:%SZ)"; end="$(date -u -d '+1 hour' +%Y-%m-%dT%H:%M:%SZ)"
  curl -s -o /dev/null -w '%{http_code}' --max-time 10 \
    -H "Authorization: Bearer $1" -H 'Content-Type: application/json' -H "X-Correlation-Id: $3" \
    -d "$(jq -n --arg l "$2" --arg s "$now" --arg e "$end" --arg d "$4" \
          '{type:2,scope:1,targetLineId:$l,startsAtUtc:$s,endsAtUtc:$e,description:$d,affectedStopIds:[]}')" \
    "$API/api/v1/disruptions"
}

notifications() { curl -fsS --max-time 10 -H "Authorization: Bearer $1" "$NOTIF/api/v1/notifications"; }

wait_for() { # token correlation-id -> seconds waited, or fails
  local t=0 list
  while [ "$t" -le "$WAIT_SECONDS" ]; do
    list="$(notifications "$1" 2>/dev/null || echo '{"data":[]}')"
    if [ "$(echo "$list" | jq --arg c "$2" '[.data[] | select(.correlationId==$c)] | length')" -ge 1 ]; then echo "$t"; return 0; fi
    sleep 2; t=$((t+2))
  done
  return 1
}

step "Both components are up"
API_HEALTH="$(curl -fsS --max-time 5 "$API/health" || true)"
NOTIF_HEALTH="$(curl -fsS --max-time 5 "$NOTIF/health" || true)"
echo "$API_HEALTH" | grep -q '"status":"Healthy"' && ok "API Healthy ($(echo "$API_HEALTH" | jq -r .version))" || bad "API not healthy"
echo "$NOTIF_HEALTH" | grep -q '"status":"Healthy"' && ok "Notifications Healthy ($(echo "$NOTIF_HEALTH" | jq -r .version))" || bad "Notifications not healthy"

step "Test data (staff)"
STAFF_TOKEN="$(login "$STAFF_EMAIL" "$STAFF_PASSWORD")"
[ -n "$STAFF_TOKEN" ] && [ "$STAFF_TOKEN" != "null" ] && ok "staff login" || { bad "staff login"; exit 1; }
S1="$(create "$STAFF_TOKEN" /api/v1/stops "{\"code\":\"E2E-A-$RUN\",\"name\":\"E2E stop A $RUN\"}")"
S2="$(create "$STAFF_TOKEN" /api/v1/stops "{\"code\":\"E2E-B-$RUN\",\"name\":\"E2E stop B $RUN\"}")"
LINE="$(create "$STAFF_TOKEN" /api/v1/lines "$(jq -n --arg c "E2E-$RUN" --arg a "$S1" --arg b "$S2" '{code:$c,name:("E2E line " + $c),defaultCapacity:50,stopIds:[$a,$b]}')")"
[ -n "$LINE" ] && [ "$LINE" != "null" ] && ok "line $LINE with 2 stops" || { bad "create line"; exit 1; }

step "Passenger subscribes to the line (notification service)"
P_EMAIL="e2e-$RUN@metro.test"; P_PASSWORD="E2e-$(openssl rand -hex 6)A1"
create "" /api/v1/users "$(jq -n --arg e "$P_EMAIL" --arg p "$P_PASSWORD" '{name:"E2E passenger",email:$e,password:$p}')" >/dev/null
P_TOKEN="$(login "$P_EMAIL" "$P_PASSWORD")"
[ -n "$P_TOKEN" ] && [ "$P_TOKEN" != "null" ] && ok "passenger registered and logged in" || { bad "passenger login"; exit 1; }
CODE="$(http_code -H "Authorization: Bearer $P_TOKEN" -H 'Content-Type: application/json' \
  -d "{\"targetType\":1,\"targetId\":\"$LINE\",\"inAppEnabled\":true}" "$NOTIF/api/v1/subscriptions")"
[ "$CODE" = "201" ] || [ "$CODE" = "200" ] && ok "subscription created (HTTP $CODE)" || bad "subscription HTTP $CODE"

step "SUB-S1: staff cancels the line -> passenger gets one notification (< ${WAIT_SECONDS}s)"
C1="e2e-$RUN-1"
CODE="$(disruption "$STAFF_TOKEN" "$LINE" "$C1" "E2E cancellation $RUN")"
[ "$CODE" = "201" ] && ok "disruption created (HTTP 201, X-Correlation-Id $C1)" || bad "disruption HTTP $CODE"
if SECS="$(wait_for "$P_TOKEN" "$C1")"; then ok "notification with correlation id $C1 after ~${SECS}s"
else
  N="$(notifications "$P_TOKEN" | jq '.data | length')"
  bad "no notification with correlation id $C1 after ${WAIT_SECONDS}s (passenger has $N notifications)"
fi

if $FAULT; then
  step "SUB-S3 / NFR-AV-01: notification service down"
  docker stop "$NOTIF_CONTAINER" >/dev/null && ok "stopped $NOTIF_CONTAINER"
  CODE="$(http_code "$API/api/v1/lines")"; [ "$CODE" = "200" ] && ok "consultation still works (GET /api/v1/lines 200)" || bad "GET /api/v1/lines HTTP $CODE"
  C2="e2e-$RUN-2"
  CODE="$(disruption "$STAFF_TOKEN" "$LINE" "$C2" "E2E second cancellation while notifications is down $RUN")"
  [ "$CODE" = "201" ] && ok "disruption accepted while notifications is down (HTTP 201)" || bad "disruption HTTP $CODE"

  step "Recovery: restart -> the waiting event is delivered"
  docker start "$NOTIF_CONTAINER" >/dev/null && ok "started $NOTIF_CONTAINER"
  if SECS="$(wait_for "$P_TOKEN" "$C2")"; then ok "event from the outage delivered ~${SECS}s after restart"
  else bad "event $C2 not delivered within ${WAIT_SECONDS}s after restart"; fi
fi

step "FR-SUB-06 / NFR-REL-02: exactly one notification per event"
LIST="$(notifications "$P_TOKEN")"
for c in "$C1" ${C2:+"$C2"}; do
  N="$(echo "$LIST" | jq --arg c "$c" '[.data[] | select(.correlationId==$c)] | length')"
  [ "$N" = "1" ] && ok "$c -> 1 notification" || bad "$c -> $N notifications"
done

echo; echo "Result: $PASS passed, $FAIL failed (run $RUN)"
[ "$FAIL" -eq 0 ]
