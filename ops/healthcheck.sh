#!/usr/bin/env bash
# Uptime probe for cron / an external monitor. Exit 0 = Healthy, 1 = Degraded (works, needs a look), 2 = down/unhealthy.
#   ops/healthcheck.sh http://127.0.0.1:5080/health
set -uo pipefail
url="${1:-http://127.0.0.1:5080/health}"
body="$(curl -fsS --max-time 8 "$url" 2>&1)"; rc=$?
if [ $rc -ne 0 ]; then printf '{"status":"Down","detail":"%s"}\n' "$(echo "$body" | tr -d '"\n' | cut -c1-120)"; exit 2; fi
echo "$body"
case "$body" in
  *'"status":"Healthy"'*) exit 0 ;;
  *'"status":"Degraded"'*) exit 1 ;;
  *) exit 2 ;;
esac
