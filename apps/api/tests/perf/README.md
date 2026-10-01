# Synthetic load test (not part of `dotnet test`)

Deterministic 12,000-title catalog (70 % movies / 30 % TV, 19 genres, 30,000 people, 120,000 credits, ratings,
artwork gaps, 2,000 users with 112k interactions + 203k events) for measuring queries at a realistic size.
Generated into a separate database; nothing large is committed.

```sh
docker compose exec -T db psql -U cinematch -d postgres -c "CREATE DATABASE cinematch_perf OWNER cinematch;"
# start an API on :5081 against it (applies migrations; catalog sync off)
env ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5081 \
  "ConnectionStrings__Default=Host=localhost;Port=55432;Database=cinematch_perf;Username=cinematch;Password=cinematch_dev" \
  Catalog__AllowDevelopmentCatalog=false Catalog__Sync__Enabled=false \
  RateLimiting__CredentialsPermitLimit=100000 RateLimiting__DecisionPermitLimit=100000 \
  dotnet run --project src/CineMatch.Api
# seed (password hash of an existing "Passw0rd!" account; all perf-* users share it)
PW=$(docker compose exec -T db psql -U cinematch -d cinematch -Atc "select password_hash from users limit 1")
docker compose exec -T db psql -U cinematch -d cinematch_perf -v pwhash="$PW" -f - < tests/perf/seed-perf.sql
node tests/perf/bench.mjs     # p50/p95 per endpoint (users perf-new/light/mature/heavy)
node tests/perf/paging.mjs    # no duplicates/gaps across pages for every sort
node tests/perf/load.mjs      # mixed concurrent load
```
