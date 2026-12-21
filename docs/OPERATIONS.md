# CineMatch — Operations runbook

For whoever deploys and runs CineMatch. Everything here is exercised by the release gate (`.github/workflows/ci.yml`, `ops/`);
commands are copy-paste. Product/architecture context: `PROJECT_CONTEXT.md`, `ARCHITECTURE.md`.

## 1. Topology and assumptions

```
browser ──TLS──▶ [your TLS proxy / load balancer] ──http──▶ web (nginx :80) ──▶ api (:8080) ──▶ db (PostgreSQL)
```

- **TLS is terminated in front of the `web` container** (Caddy, a cloud load balancer, a hosting platform…). The containers speak plain HTTP.
  The refresh cookie is `Secure` + `SameSite=Strict` + httpOnly, so the site must be reached over `https://` in production.
- Tell nginx who that proxy is: **`TRUSTED_PROXY_CIDR`** (e.g. `10.0.0.0/8`). Then nginx takes the real client address from the
  proxy's `X-Forwarded-For` and passes exactly one address to the API; without it every user shares the proxy's address in the per-IP
  rate limits and login lockouts (the API refuses to start in this situation when `APP_PUBLIC_URL` is https). Forged
  `X-Forwarded-For` headers from clients are ignored. Have the proxy send `X-Forwarded-Proto: https`: nginx then adds HSTS.
- The API (`:5080`) and the database (`:55432`) are published on **127.0.0.1 only**. Do not expose them.
- One API instance is assumed (in-memory caches, the e-mail outbox and the failure counters are per instance; migrations run on start).

## 2. Configuration

Set in `.env` next to `docker-compose.yml` (never commit it; `.env.example` lists every key). **Secrets live only in the environment.**

| Variable | Purpose | If wrong |
|---|---|---|
| `POSTGRES_PASSWORD` | database password | compose refuses to start when empty |
| `JWT_SIGNING_KEY` | token signing key, `openssl rand -base64 48` | **API refuses to start** (missing, <32 bytes, or a placeholder) |
| `APP_PUBLIC_URL` | public https address of the site; reset links, canonical URLs, Open Graph URLs, `robots.txt` and the sitemaps are built from it | **API refuses to start** (missing/invalid; https on localhost) |
| `AUTH_COOKIE_SECURE` | keep `true` | **refuses to start** if `false` while `APP_PUBLIC_URL` is https |
| `TRUSTED_PROXY_CIDR` | your TLS proxy's address range | **API refuses to start** on a public https deployment without trusted proxy networks (compose sets the Docker ranges for the API; this variable is the nginx side) |
| `TMDB_API_KEY` or `TMDB_READ_ACCESS_TOKEN` | catalog sync + "Nerede izlenir?" | no catalog sync (warning); with `CATALOG_ALLOW_DEVELOPMENT=true` on a public deployment the API **refuses to start** |
| `CATALOG_ALLOW_DEVELOPMENT` | built-in 30-title sample catalog | must be `false` in production |
| `EMAIL_HOST`, `EMAIL_PORT`, `EMAIL_USERNAME`, `EMAIL_PASSWORD`, `EMAIL_FROM_ADDRESS`, `EMAIL_FROM_NAME`, `EMAIL_USE_TLS` | password-reset / "password changed" mail | host and from-address half-set → **refuses to start**; unset → mail is dropped with a warning (forgot-password still answers 202) |
| `CONTACT_EMAIL` | privacy-page contact line (baked in at web build time) | line omitted |
| `RATE_LIMIT_CREDENTIALS/REFRESH/DECISION` | per-IP limits per minute (10 / 60 / 60) | raise only for load runs |
| `SHADOW_ENABLED`, `SHADOW_SAMPLE_RATE` | V2 shadow (see §7) | **off by default** |

At start the API (outside Development/Testing) evaluates `ProductionConfiguration` and **stops with a list of what is wrong**
(`docker compose logs api` shows `Configuration: …` lines at Critical level); softer findings are logged as warnings.
Fail-fast: public URL, cookie/https consistency, trusted proxy networks on https, JWT key quality, wildcard CORS, half-configured
e-mail, development catalog on a public site. Warnings: plain-http URL, e-mail/TMDB absent, `ApplyMigrationsOnStartup`, shadow enabled.

## 3. Deploy, upgrade, roll back

First deploy: `cp .env.example .env`, fill it in, `docker compose up -d --build --wait`. Migrations run when the API starts
(`Database__ApplyMigrationsOnStartup=true` in compose). `curl -fsS http://127.0.0.1:5080/health` must say `Healthy`.

Upgrade:
1. `ops/backup.sh` (and copy the dump off the host).
2. `git pull && docker compose up -d --build --wait` — the API applies new migrations on start; the old API container stops first, so there is a short interruption.
3. `ops/smoke.sh` (set `WEB=https://your-domain`), watch `/health` for a few minutes.

Roll back: migrations are forward-only. If a release must be undone after its migration ran: check out the previous version,
**restore the pre-upgrade backup** (`CONFIRM_RESTORE=yes ops/restore.sh <dump> --replace-live`) and `docker compose up -d --build --wait`.
Data written after the backup is lost — decide quickly, and prefer fixing forward for small problems.

Several API replicas: run migrations as a one-off step instead (`dotnet ef database update` with the production connection string, or start one replica first) and set `Database__ApplyMigrationsOnStartup=false`.

## 4. Backup and restore

- **Backup:** `ops/backup.sh` — `pg_dump` custom format into `./backups` (`BACKUP_DIR` to change), written to a temp name, verified readable by `pg_restore`, checksummed, `chmod 600`.
  **Retention:** dumps older than `BACKUP_KEEP_DAYS` (14) are deleted, but never below the newest `BACKUP_MIN_KEEP` (3), so a stalled schedule cannot delete the last good ones.
- **Schedule** (cron, daily 03:15, and copy off the host — a backup on the same disk is not a backup):
  `15 3 * * * cd /srv/cinematch && ops/backup.sh >> /var/log/cinematch-backup.log 2>&1 && rclone copy backups remote:cinematch-backups`
  Alert when the log line `"component":"backup"` with `ERROR` appears or when no new dump exists after 26 h.
- **Restore drill (monthly, and before relying on a new setup):** `ops/restore-drill.sh` backs up, restores into a side database, compares counts and migration version, drops the copy. Non-destructive.
  A restore of a specific dump next to the live database: `ops/restore.sh backups/cinematch-<stamp>.dump` (creates `cinematch_restore`).
- **Disaster recovery:** `CONFIRM_RESTORE=yes ops/restore.sh backups/cinematch-<stamp>.dump --replace-live` stops web/api, replaces the database, restarts them.
  Verified by drill: with all data deleted, the replace restored every row and the API returned to healthy.
- The dump contains personal data (e-mails, password hashes, interactions): keep it as protected as the database; delete copies of accounts a user asked to be erased only after they age out under your retention. **The privacy policy promises 14 days**, so keep `BACKUP_KEEP_DAYS` at 14 and prune the off-host copies on the same schedule (or change the text on web and mobile with it).

## 5. Monitoring and alerting (no extra stack)

`GET /health` (API port; not routed through nginx) returns JSON: `Healthy` / `Degraded` (HTTP 200) or `Unhealthy` (503, database down).
Checks: `database`, `catalog` (provider, last sync status, counts), `operations` (failure counters over the last 15 minutes).

| Signal | Source | Degraded when (15 min) | Typical cause |
|---|---|---|---|
| API 5xx | middleware counter | ≥ 10 | bug, database trouble |
| Worker failures | catalog sync cycle, impression writer, retention, health sampler | ≥ 3 | database/provider outage |
| Provider failures | TMDB sync units, "Nerede izlenir?" lookups | ≥ 10 | TMDB outage, quota, bad credentials |
| E-mail failures | outbox send errors, dropped messages | ≥ 3 | SMTP down/credentials |

Thresholds: `Observability__Window`, `__MaxHttp5xx`, `__MaxWorkerFailures`, `__MaxProviderFailures`, `__MaxEmailFailures`.
Counters are per instance and in memory (a restart resets them) — the logs are the record.

- **Uptime monitor:** point any external checker at `/health` (expect HTTP 200 and body containing `"status":"Healthy"`), or run
  `ops/healthcheck.sh http://127.0.0.1:5080/health` from cron (exit 0 healthy, 1 degraded, 2 down). Docker's own healthcheck restarts nothing on Degraded.
- **Logs:** JSON lines on stdout (`docker compose logs api`), rotated by Docker (10 MB × 5). Useful filters (`jq`): `select(.LogLevel=="Error" or .LogLevel=="Critical")`;
  messages `Catalog sync cycle failed`, `Sending an e-mail failed`, `Streaming availability … failed`, `Unhandled exception on …`, `Configuration: …`.
  CineMatch does not log tokens, passwords, reset links or recipient addresses (outside Development) and the TMDB client logger is disabled so API keys never reach the logs; note that an SMTP library exception message can itself contain an address, so treat logs as personal data and restrict access.
- Suggested alerts: `/health` not 200 for 2 minutes; status `Degraded` for 10 minutes; backup older than 26 h; disk > 80 %; container restarts.

## 6. Security and release checks

Run before every release (all are automated in CI except the dependency review of Docker base images):

- `ops/check-repo-hygiene.sh` — no env files, keys, dumps or secret-looking content tracked.
- `dotnet test` — includes the access-control gate (`SecurityRegressionTests`: every endpoint is protected or on an explicit public list; anonymous calls get 401; forged JWTs refused; no CORS grant; no stack traces), IDOR tests (lists, reviews, account export), lockout/rate-limit tests, migration upgrade tests (previous-release database and empty database), fail-fast configuration tests.
- `dotnet list package --vulnerable --include-transitive` and `npm audit` — must be clean (CI fails otherwise).
- Playwright suite (`apps/web/e2e`) against the real images: sign-up/in/out, onboarding, home, discover/search, detail, rating/review, library/lists, settings, 390/1024/1536 px overflow checks, axe (WCAG 2.1 A/AA, serious/critical fail).
- `ops/smoke.sh` — headers (CSP, nosniff, frame, HSTS only behind https), no swagger, 401 on protected endpoints, non-root API container, loopback-only ports.
- `node ops/load-smoke.mjs` — mixed authenticated workload; fails on any 5xx or p95 above 2.5 s (a smoke test on a shared runner, not a benchmark).

Local run of the whole gate (does not touch your dev/prod stack — own compose project and volume):
`ops/stack.sh up` → `cd apps/web && npx playwright test` (set `E2E_BASE_URL`, `PW_CHANNEL=chrome` to use installed Chrome) → `ops/smoke.sh` → `ops/stack.sh down`.
Use `STACK_WEB_PORT/STACK_API_PORT/STACK_DB_PORT` when the default ports are taken.

### Community moderation

Members can report reviews, members and shared lists; the terms promise a review **within 24 hours**. Reports wait at `/moderation` (link in the account menu, moderators only).

- Make an existing account a moderator: `ops/moderator.sh grant someone@example.com` (`revoke` takes it back). Without a moderator nobody is mailed and nobody can open the queue — grant at least one before launch.
- Moderators get one e-mail when reports start coming in (at most one per hour); this needs working SMTP.
- "Kaldır" hides a review from everyone but its author; "Askıya al" blocks sign-in, ends open sessions and hides everything the member wrote. Both can be undone under "Kaldırılanlar".

## 7. Shadow rollout (V2 recommendation engine)

V1 serves everyone; **V2 shadow is OFF** (`SHADOW_ENABLED=false`, shipped default, covered by a test). Impression measurement is on (retention 30 days).
Enable only after launch, when real traffic exists, and in steps — the 13D mechanism:

1. `SHADOW_ENABLED=true SHADOW_SAMPLE_RATE=0.01` in `.env`, `docker compose up -d api` (the API logs `Configuration: Recommendations:Shadow is ENABLED`). Sampling is per user (deterministic hash), cohorts are nested, so raising the rate only adds users.
2. Watch `/health` and the shadow health samples (`recommendation_health_samples`); latency and failure counters must stay flat; widen to 0.05 → 0.25 only while they do.
3. **Kill switch:** set `SHADOW_ENABLED=false` and `docker compose up -d api` (seconds). With a mounted `appsettings` file the same setting is read live without a restart (`IOptionsMonitor`).
4. Decisions on V2 serving or match percentages need the go/no-go criteria in `docs/ARCHITECTURE.md` (13D) to report `Go` on real data — not before.

## 8. Troubleshooting

- **API container restarting:** `docker compose logs api | head` — a `Configuration: …` Critical line says exactly which setting to fix.
- **`/health` 503:** database check failed — `docker compose ps db`, `docker compose logs db`; the API recovers by itself when the database returns.
- **Reset mails not arriving:** `/health` `emailFailures` > 0 → SMTP credentials/host; `Email is not configured` warning → variables missing. Users are never told, by design (forgot-password always answers 202).
- **"Nerede izlenir?" shows "alınamadı":** `providerFailures` rising → TMDB reachability/quota; the page keeps working. Results are cached 6 h, failures 30 s.
- **Everybody gets 429 on login:** per-IP limits see one address → `TRUSTED_PROXY_CIDR` is wrong/missing (see §1).
- **Locked-out account:** 10 failed sign-ins lock an account for 15 minutes; a password reset clears it.

## 9. Search engines and link previews

- The API builds the public title pages, `robots.txt` and the sitemaps (nginx forwards them); they use `APP_PUBLIC_URL`, never the request's host name — set it to the final public address *before* anyone submits a sitemap. The API fetches the web app's `index.html` from `http://web/index.html` (compose service name; `Seo__IndexHtmlUrl` to change it).
- After the first deploy: open `/robots.txt` and `/sitemap.xml` on the public address, then add the site to Google Search Console and Bing Webmaster Tools and submit `/sitemap.xml`. Check a film link in a chat app (preview card) and in Facebook's Sharing Debugger.
- The sitemaps list only titles that are adult-free, have a poster, an overview of ≥40 characters, full details and a genre. Right after a catalog expansion few titles are enriched; the files grow as background enrichment runs (`/health` shows catalog counts). Knobs: `Seo__SitemapPageSize` (10000), `Seo__SitemapCache` (`00:30:00`; `00:00:00` disables), `Seo__MinOverviewLength` (40), `Seo__IndexHtmlCache` (`00:01:00`).
- Quick checks: `curl -sI https://SITE/movie/<id>` → `301` to `/film/…`; `curl -sI https://SITE/film/x-<random uuid>` → `404`; `curl -sI https://SITE/search` → `X-Robots-Tag: noindex, follow`; `curl -sI https://SITE/api/v1/catalog` → `X-Robots-Tag: noindex, nofollow`. `ops/smoke.sh` runs the same checks.
- If film pages show the default tags or fail with 503, the API cannot read `index.html` from the web container (check `docker compose logs api` for "Could not fetch the web entry document").
