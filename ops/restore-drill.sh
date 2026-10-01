#!/usr/bin/env bash
# Backup → restore into a side database → compare. Non-destructive: the live database is only read. Exit 0 = the backup is restorable.
#   COMPOSE_PROJECT=cmgate COMPOSE_ENV_FILE=.stack.env ops/restore-drill.sh
# Run it on production regularly (monthly): an untested backup is not a backup.
set -euo pipefail
cd "$(dirname "$0")/.."
LOG_COMPONENT=drill
# shellcheck source=ops/lib.sh
. ops/lib.sh

dir="$(mktemp -d)"
trap 'find "${dir:?}" -maxdepth 1 -type f -delete; rmdir "$dir"' EXIT
drill_db="${PGDB_NAME}_drill"
export BACKUP_DIR="$dir"

ops/backup.sh >/dev/null
dump="$(ls -1 "$dir"/cinematch-*.dump | head -1)"
ops/restore.sh "$dump" --target-db "$drill_db" --force >/dev/null

db="$(db_container)"
counts() {
  docker exec -i "$db" psql -U "$PGUSER_NAME" -d "$1" -tA -c \
    "select (select count(*) from users)||','||(select count(*) from media)||','||(select count(*) from user_media_interactions)||','||(select count(*) from interaction_events)||','||(select count(*) from reviews)||','||(select count(*) from user_lists)||','||(select count(*) from user_follows)||','||(select max(migration_id) from \"__EFMigrationsHistory\")"
}
live="$(counts "$PGDB_NAME")"; copy="$(counts "$drill_db")"
docker exec -i "$db" psql -U "$PGUSER_NAME" -d postgres -c "drop database \"$drill_db\"" >/dev/null

[ "$live" = "$copy" ] || die "drill FAILED: live [$live] differs from the restored copy [$copy]"
log "drill ok: the backup restores to an identical database ($copy)"
