#!/usr/bin/env bash
# Disposable production-like stack (the real Docker images + compose file) for release checks: E2E, smoke, backup drills.
# Uses its own compose project and volume, so it never touches a running dev/production stack or its data.
#
#   ops/stack.sh up      # generates throwaway secrets into .stack.env (git-ignored), builds, starts, waits until the catalog is seeded
#   ops/stack.sh down    # stops it and deletes its volume
#   ops/stack.sh env     # prints the connection summary
set -euo pipefail
cd "$(dirname "$0")/.."

export COMPOSE_PROJECT="${STACK_PROJECT:-cmgate}"
export COMPOSE_ENV_FILE="${STACK_ENV_FILE:-.stack.env}"
WEB_PORT="${STACK_WEB_PORT:-8088}"; API_PORT="${STACK_API_PORT:-5080}"; DB_PORT="${STACK_DB_PORT:-55432}"
# shellcheck source=ops/lib.sh
LOG_COMPONENT=stack . ops/lib.sh

rand() { openssl rand -base64 "$1" | tr -d '\n'; }

case "${1:-}" in
  up)
    if [ ! -f "$COMPOSE_ENV_FILE" ]; then
      umask 077
      cat > "$COMPOSE_ENV_FILE" <<ENV
POSTGRES_PASSWORD=$(openssl rand -hex 16)
JWT_SIGNING_KEY=$(rand 48)
CATALOG_ALLOW_DEVELOPMENT=true
AUTH_COOKIE_SECURE=true
APP_PUBLIC_URL=http://localhost:$WEB_PORT
WEB_PORT=$WEB_PORT
API_PORT=$API_PORT
POSTGRES_PORT=$DB_PORT
RATE_LIMIT_CREDENTIALS=100000
RATE_LIMIT_REFRESH=100000
RATE_LIMIT_DECISION=100000
ENV
      log "wrote $COMPOSE_ENV_FILE with throwaway secrets"
    fi
    compose up -d --build --wait --wait-timeout 300
    log "stack is healthy; waiting for the built-in catalog to be seeded"
    for _ in $(seq 1 60); do
      if curl -fsS --max-time 5 "http://127.0.0.1:$(env_value API_PORT)/health" 2>/dev/null | grep -q '"totalMedia":[1-9]'; then log "catalog ready"; exit 0; fi
      sleep 3
    done
    die "the catalog was not seeded within 3 minutes"
    ;;
  down)
    compose down -v --remove-orphans
    rm -f "$COMPOSE_ENV_FILE"
    ;;
  env)
    echo "web:  http://localhost:$(env_value WEB_PORT)"
    echo "api:  http://127.0.0.1:$(env_value API_PORT)  (health: /health)"
    echo "db:   127.0.0.1:$(env_value POSTGRES_PORT)"
    ;;
  *) die "usage: ops/stack.sh up|down|env" ;;
esac
