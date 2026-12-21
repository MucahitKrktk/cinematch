#!/usr/bin/env bash
# Grants or takes away the moderator flag of an existing account.
#   ops/moderator.sh grant  someone@example.com
#   ops/moderator.sh revoke someone@example.com
set -euo pipefail
cd "$(dirname "$0")/.."
LOG_COMPONENT=moderator
. ops/lib.sh

case "${1:-}" in grant) flag=true ;; revoke) flag=false ;; *) die "usage: ops/moderator.sh grant|revoke <e-mail>" ;; esac
email="${2:?an e-mail address is required}"
db_name="$(env_value POSTGRES_DB)"; db_user="$(env_value POSTGRES_USER)"

# The address is passed as a psql variable (:'email'), never pasted into the statement.
changed="$(printf '%s\n' "UPDATE users SET is_moderator = $flag WHERE email = lower(:'email') RETURNING display_name;" |
  docker exec -i "$(db_container)" psql -qtAX -v ON_ERROR_STOP=1 -v email="$email" -U "${db_user:-cinematch}" -d "${db_name:-cinematch}")"
[ -n "$changed" ] || die "no account with that address"
log "$1: $changed"
