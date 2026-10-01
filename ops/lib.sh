#!/usr/bin/env bash
# Shared helpers for the ops scripts. Source it; do not run it.

# Which compose project / env file the scripts talk to (defaults: the production project in the repo root with .env).
COMPOSE_PROJECT="${COMPOSE_PROJECT:-}"
COMPOSE_ENV_FILE="${COMPOSE_ENV_FILE:-.env}"

compose() {
  local args=()
  [ -n "$COMPOSE_PROJECT" ] && args+=(-p "$COMPOSE_PROJECT")
  [ -f "$COMPOSE_ENV_FILE" ] && args+=(--env-file "$COMPOSE_ENV_FILE")
  docker compose "${args[@]}" "$@"
}

log() { printf '{"time":"%s","component":"%s","message":"%s"}\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ)" "${LOG_COMPONENT:-ops}" "$*"; }
die() { log "ERROR: $*" >&2; exit 1; }

# Reads KEY from the env file (without sourcing it: values may contain shell characters).
env_value() {
  [ -f "$COMPOSE_ENV_FILE" ] || return 0
  { grep -E "^$1=" "$COMPOSE_ENV_FILE" || true; } | tail -n1 | cut -d= -f2-
}

db_container() {
  local id
  id="$(compose ps -q db)"
  [ -n "$id" ] || die "the db service is not running (project '${COMPOSE_PROJECT:-default}')"
  printf '%s' "$id"
}

PGUSER_NAME="$(env_value POSTGRES_USER)"; PGUSER_NAME="${PGUSER_NAME:-cinematch}"
PGDB_NAME="$(env_value POSTGRES_DB)";     PGDB_NAME="${PGDB_NAME:-cinematch}"

# sha256 on both Linux (sha256sum) and macOS (shasum). Run from the file's directory; the .sha256 file holds "hash  name".
sha256_write() { if command -v sha256sum >/dev/null; then sha256sum "$1" > "$1.sha256"; else shasum -a 256 "$1" > "$1.sha256"; fi; }
sha256_verify() { if command -v sha256sum >/dev/null; then sha256sum -c "$1.sha256" >/dev/null; else shasum -a 256 -c "$1.sha256" >/dev/null; fi; }
