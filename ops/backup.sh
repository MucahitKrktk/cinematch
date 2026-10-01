#!/usr/bin/env bash
# Logical backup of the CineMatch database: pg_dump custom format, verified, checksummed, old ones pruned.
#
#   ops/backup.sh                      # dump into ./backups, keep 14 days
#   BACKUP_DIR=/mnt/backups BACKUP_KEEP_DAYS=30 ops/backup.sh
#
# Exit code 0 only when the dump exists, is readable by pg_restore and its checksum was written.
set -euo pipefail
cd "$(dirname "$0")/.."
LOG_COMPONENT=backup
# shellcheck source=ops/lib.sh
. ops/lib.sh

BACKUP_DIR="${BACKUP_DIR:-./backups}"
KEEP_DAYS="${BACKUP_KEEP_DAYS:-14}"
MIN_KEEP="${BACKUP_MIN_KEEP:-3}" # never prune below this many dumps, whatever their age (a stalled cron must not delete the last good ones)

mkdir -p "$BACKUP_DIR"
chmod 700 "$BACKUP_DIR"
db="$(db_container)"
stamp="$(date -u +%Y%m%dT%H%M%SZ)"
out="$BACKUP_DIR/cinematch-$stamp.dump"

log "dumping database '$PGDB_NAME' to $out"
# Dump to a temp name first: a half-written file must never look like a backup.
if ! docker exec "$db" pg_dump -U "$PGUSER_NAME" -d "$PGDB_NAME" --format=custom --compress=6 --no-owner --no-acl > "$out.partial"; then
  rm -f "$out.partial"; die "pg_dump failed"
fi
chmod 600 "$out.partial"

# The archive must be readable end to end by pg_restore (catches truncated or corrupt output) and not suspiciously tiny.
tables="$(docker exec -i "$db" pg_restore --list < "$out.partial" | grep -c ' TABLE DATA ' || true)"
[ "$tables" -ge 5 ] || { rm -f "$out.partial"; die "dump has only $tables data sections: refusing to keep it"; }
mv "$out.partial" "$out"
( cd "$BACKUP_DIR" && sha256_write "$(basename "$out")" )
log "ok: $(basename "$out") $(wc -c < "$out" | tr -d ' ') bytes, $tables tables"

# Retention: delete dumps older than KEEP_DAYS, but always keep the newest MIN_KEEP.
idx=0
while IFS= read -r f; do
  [ -n "$f" ] || continue
  idx=$((idx + 1))
  [ "$idx" -le "$MIN_KEEP" ] && continue
  if [ -n "$(find "$f" -mtime +"$KEEP_DAYS" -print 2>/dev/null)" ]; then
    rm -f "$f" "$f.sha256"; log "pruned $(basename "$f")"
  fi
done < <(ls -1t "$BACKUP_DIR"/cinematch-*.dump 2>/dev/null || true)
log "retention: $(ls -1 "$BACKUP_DIR"/cinematch-*.dump | wc -l | tr -d ' ') dump(s) kept"
