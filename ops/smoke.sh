#!/usr/bin/env bash
# Production-image smoke: the checks a deploy must pass before anyone is told it is live.
#   WEB=http://localhost:8088 API_HEALTH=http://127.0.0.1:5080/health ops/smoke.sh
set -uo pipefail
cd "$(dirname "$0")/.."
WEB="${WEB:-http://localhost:8088}"; API_HEALTH="${API_HEALTH:-http://127.0.0.1:5080/health}"
fail=0
check() { if eval "$2" >/dev/null 2>&1; then echo "PASS  $1"; else echo "FAIL  $1"; fail=1; fi; }

check "web serves the SPA"                         "curl -fsS $WEB/ | grep -q '<div id=\"root\"'"
check "deep links fall back to the SPA (/privacy)" "curl -fsS $WEB/privacy | grep -q '<div id=\"root\"'"
check "API answers through the proxy"              "curl -fsS '$WEB/api/v1/catalog?pageSize=1' | grep -q '\"items\"'"
check "/health is Healthy or Degraded (never Unhealthy)" "curl -fsS $API_HEALTH | grep -Eq '\"status\":\"(Healthy|Degraded)\"'"
check "database check reports Healthy"             "curl -fsS $API_HEALTH | grep -Eq '\"database\":\\{\"status\":\"Healthy\"'"
check "CSP, nosniff and frame protection are sent" "curl -fsSI $WEB/ | grep -qi '^content-security-policy:' && curl -fsSI $WEB/ | grep -qi '^x-content-type-options: nosniff' && curl -fsSI $WEB/ | grep -qi '^x-frame-options: DENY'"
check "HSTS only when the outer proxy says https"  "! curl -fsSI $WEB/ | grep -qi '^strict-transport-security' && curl -fsSI -H 'X-Forwarded-Proto: https' $WEB/ | grep -qi '^strict-transport-security: max-age='"
check "nginx does not reveal its version"          "! curl -fsSI $WEB/ | grep -Ei '^server:.*[0-9]'"
check "API docs are not exposed (swagger)"         "! curl -s ${API_HEALTH%/health}/swagger/index.html | grep -qi swagger-ui && ! curl -s $WEB/api/swagger/index.html | grep -qi swagger-ui"
check "protected endpoint refuses anonymous (401)" "[ \"\$(curl -s -o /dev/null -w '%{http_code}' $WEB/api/v1/library)\" = 401 ]"
check "error responses carry no stack traces"      "! curl -s -X POST -H 'content-type: application/json' -d '{ bad' $WEB/api/v1/auth/login | grep -Eq 'System\\.|   at '"

if [ -n "${COMPOSE_PROJECT:-}" ]; then
  . ops/lib.sh
  api="$(compose ps -q api)"; db="$(compose ps -q db)"
  check "API container runs as a non-root user"    "[ \"\$(docker exec $api id -u)\" != 0 ]"
  check "database port is published on loopback only" "docker port $db 5432 | grep -q '^127.0.0.1:'"
  check "API port is published on loopback only"   "docker port $api 8080 | grep -q '^127.0.0.1:'"
  check "restart policy is unless-stopped"         "[ \"\$(docker inspect -f '{{.HostConfig.RestartPolicy.Name}}' $api)\" = unless-stopped ]"
fi
[ "$fail" -eq 0 ] && echo "production smoke: ok" || { echo "production smoke: FAILED"; exit 1; }
