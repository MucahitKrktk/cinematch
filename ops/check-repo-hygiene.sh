#!/usr/bin/env bash
# Fails when anything that looks like a secret or local data is tracked by git. Run in CI and before every release.
set -uo pipefail
cd "$(dirname "$0")/.."
bad=0
tracked="$(git ls-files)"

echo "$tracked" | grep -E '(^|/)\.env($|\.)' | grep -v -E '\.env\.example$' && { echo "^ env file tracked"; bad=1; }
echo "$tracked" | grep -E '\.(pem|key|pfx|p12|dump|sql\.gz)$|(^|/)backups/|(^|/)\.stack\.env$' && { echo "^ key/backup/stack-env file tracked"; bad=1; }
echo "$tracked" | grep -E '(^|/)appsettings\.(Production|Staging)\.json$' && { echo "^ environment-specific settings tracked"; bad=1; }

# Content: private keys, JWTs, long credential-looking assignments (placeholders and the documented dev password are allowed).
hits="$(git grep -I -n -E -e '-----BEGIN [A-Z ]*PRIVATE KEY-----' -e 'eyJ[A-Za-z0-9_-]{20,}\.[A-Za-z0-9_-]{20,}\.[A-Za-z0-9_-]{10,}' -e 'AKIA[0-9A-Z]{16}' -e '(api[_-]?key|secret|token|password)[A-Za-z_]*["'"'"']?[[:space:]]*[:=][[:space:]]*["'"'"'][A-Za-z0-9+/_=-]{24,}["'"'"']' -- . ':!package-lock.json' ':!**/*.lock' ':!apps/api/tests/**/obj/**' 2>/dev/null | grep -v -E 'example|placeholder|integration-tests-only|not-a-real|fake-|xK3v9Qm2' || true)"
[ -n "$hits" ] && { echo "$hits"; echo "^ secret-looking content"; bad=1; }

# The local .env must exist only as an ignored file.
if [ -f .env ] && ! git check-ignore -q .env; then echo ".env is not ignored"; bad=1; fi
[ "$bad" -eq 0 ] && echo "repo hygiene: ok ($(echo "$tracked" | wc -l | tr -d ' ') tracked files)"
exit "$bad"
