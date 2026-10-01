#!/usr/bin/env bash
# Restores a dump made by ops/backup.sh.
#
#   Drill (safe, the default): restore into a NEW database next to the live one and check it.
#     ops/restore.sh backups/cinematch-20261001T120000Z.dump
#     ops/restore.sh backups/cinematch-20261001T120000Z.dump --target-db cinematch_drill --force
#
#   Disaster recovery: replace the live database. Stops the API, restores, starts it again.
#     CONFIRM_RESTORE=yes ops/restore.sh backups/cinematch-....dump --replace-live
set -euo pipefail
cd "$(dirname "$0")/.."
LOG_COMPONENT=restore
# shellcheck source=ops/lib.sh
. ops/lib.sh

dump="${1:-}"; shift || true
[ -n "$dump" ] && [ -f "$dump" ] || die "usage: ops/restore.sh <dump> [--target-db NAME [--force]] | [--replace-live]"
target="${PGDB_NAME}_restore"; force=no; replace=no
while [ $# -gt 0 ]; do
  case "$1" in
    --target-db) target="$2"; shift 2 ;;
    --force) force=yes; shift ;;
    --replace-live) replace=yes; shift ;;
    *) die "unknown option $1" ;;
  esac
done

if [ -f "$dump.sha256" ]; then
  ( cd "$(dirname "$dump")" && sha256_verify "$(basename "$dump")" ) || die "checksum mismatch: the dump is corrupt or was modified"
  log "checksum verified"
else
  log "WARNING: no .sha256 next to the dump; skipping the integrity check"
fi

db="$(db_container)"
psql_admin() { docker exec -i "$db" psql -v ON_ERROR_STOP=1 -U "$PGUSER_NAME" -d postgres "$@"; }

if [ "$replace" = yes ]; then
  [ "${CONFIRM_RESTORE:-}" = yes ] || die "--replace-live overwrites the live database; re-run with CONFIRM_RESTORE=yes"
  target="$PGDB_NAME"
  log "stopping web and api"
  compose stop web api
  psql_admin -c "select pg_terminate_backend(pid) from pg_stat_activity where datname = '$target' and pid <> pg_backend_pid()" >/dev/null
  psql_admin -c "drop database if exists \"$target\"" >/dev/null
else
  [ "$target" != "$PGDB_NAME" ] || die "refusing to restore over the live database without --replace-live"
  exists="$(psql_admin -tAc "select 1 from pg_database where datname = '$target'")"
  if [ -n "$exists" ]; then
    [ "$force" = yes ] || die "database '$target' already exists (use --force to replace it)"
    psql_admin -c "drop database \"$target\"" >/dev/null
  fi
fi

psql_admin -c "create database \"$target\"" >/dev/null
log "restoring $(basename "$dump") into '$target'"
docker exec -i "$db" pg_restore -U "$PGUSER_NAME" -d "$target" --no-owner --no-acl --exit-on-error < "$dump"

# What came back: the schema version and the size of the tables that matter.
docker exec -i "$db" psql -U "$PGUSER_NAME" -d "$target" -tA <<'SQL' | while IFS='|' read -r name value; do log "restored $name=$value"; done
select 'last_migration', max(migration_id) from "__EFMigrationsHistory";
select 'users', count(*) from users;
select 'media', count(*) from media;
select 'interactions', count(*) from user_media_interactions;
select 'reviews', count(*) from reviews;
select 'lists', count(*) from user_lists;
SQL

if [ "$replace" = yes ]; then
  log "starting api and web"
  compose start api web
  log "done: the live database was replaced; wait for the api health check to turn healthy"
else
  log "done: '$target' is a restored copy next to the live database (drop it when finished: psql -c 'drop database \"$target\"')"
fi
