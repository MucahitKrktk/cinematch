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

# Search engines and link previews: public pages, redirects, 404s, crawl files and noindex rules (nginx + API together).
title_id="$(curl -fsS "$WEB/api/v1/catalog?pageSize=1" 2>/dev/null | grep -Eo '"id":"[0-9a-f-]{36}"' | head -n1 | cut -d'"' -f4)"
check "a catalog title id is available for the SEO checks" "[ -n '$title_id' ]"
check "old /movie/{id} redirects permanently to /film or /dizi" "[ \"\$(curl -s -o /dev/null -w '%{http_code}' $WEB/movie/$title_id)\" = 301 ] && curl -sI $WEB/movie/$title_id | grep -Eqi '^location: /(film|dizi)/'"
check "the canonical page carries canonical, Open Graph and JSON-LD" "curl -fsSL $WEB/movie/$title_id | grep -q 'rel=\"canonical\"' && curl -fsSL $WEB/movie/$title_id | grep -q 'property=\"og:title\"' && curl -fsSL $WEB/movie/$title_id | grep -q 'application/ld+json'"
check "an unknown title is a real 404"             "[ \"\$(curl -s -o /dev/null -w '%{http_code}' $WEB/film/x-00000000-0000-0000-0000-000000000000)\" = 404 ]"
check "robots.txt is real text naming the sitemap" "curl -fsS $WEB/robots.txt | grep -q '^Sitemap: ' && ! curl -fsS $WEB/robots.txt | grep -qi '<html'"
check "sitemap index is XML with film and series files" "curl -fsS $WEB/sitemap.xml | grep -q '<sitemapindex' && curl -fsS $WEB/sitemap.xml | grep -q 'sitemap-films-1.xml'"
check "search, sign-in and the API are noindex"    "curl -sI '$WEB/search?q=x' | grep -qi '^x-robots-tag: noindex' && curl -sI $WEB/login | grep -qi '^x-robots-tag: noindex' && curl -sI '$WEB/api/v1/catalog?pageSize=1' | grep -qi '^x-robots-tag: noindex'"
check "home and /discover are indexable (no X-Robots-Tag)" "! curl -sI $WEB/ | grep -qi '^x-robots-tag' && ! curl -sI $WEB/discover | grep -qi '^x-robots-tag'"

if [ -n "${COMPOSE_PROJECT:-}" ]; then
  . ops/lib.sh
  api="$(compose ps -q api)"; db="$(compose ps -q db)"
  check "API container runs as a non-root user"    "[ \"\$(docker exec $api id -u)\" != 0 ]"
  check "database port is published on loopback only" "docker port $db 5432 | grep -q '^127.0.0.1:'"
  check "API port is published on loopback only"   "docker port $api 8080 | grep -q '^127.0.0.1:'"
  check "restart policy is unless-stopped"         "[ \"\$(docker inspect -f '{{.HostConfig.RestartPolicy.Name}}' $api)\" = unless-stopped ]"
fi
[ "$fail" -eq 0 ] && echo "production smoke: ok" || { echo "production smoke: FAILED"; exit 1; }
