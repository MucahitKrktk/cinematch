# Project Context

**CineMatch** — "Good films. Better moods."
Problem: people want to watch something but can't decide what. CineMatch helps them decide quickly through
personal recommendations, mood-based discovery and (later) swipe-based taste learning.

It is **not** a streaming service and **not** a Netflix clone. No playback.

## Users can (target product)
- Discover movies and TV shows; get personalised recommendations with a match %.
- Decide fast: "Bana bir şey seç", mood chips, Film Swipe.
- Build a library: watched, watchlist, favorites; rate and review.
- Gradually build a Taste Profile from every interaction.

## Modules
| Module | Status |
|---|---|
| App shell (sidebar, top bar + search input, routing, theme) | ✅ Phase 1 |
| Home | ✅ Phase 1 |
| Auth (register/login/logout, session restore, httpOnly refresh cookie, protected routes) | ✅ Phase 2 |
| Taste onboarding (watched → like/dislike/favorite → app) | ✅ Phase 2 |
| Production catalog: TMDB provider, background discovery + enrichment, health diagnostics | ✅ Phase 4 |
| Movie Detail (`/film/{slug}-{id}`, `/dizi/{slug}-{id}`; old `/movie/:id` redirects: hero, actions, match, cast, details, availability & reviews placeholders, similar) | ✅ Phase 5 |
| Discover (`/discover`) + Search (`/search`, ⌘K palette) | ✅ Phase 6 |
| Library (`/library/:view`), Profile + Film DNA (`/profile`), real Home watchlist | ✅ Phase 7 |
| "Bu Akşam Ne İzlesem?" decision flow (`/tonight`, Home "Bana bir şey seç") | ✅ Phase 8 |
| QA, security & production-readiness pass (12k synthetic load test, fixes) | ✅ Phase 9 |
| Movie Swipe (gestures, keyboard, taste-aware candidates, match %, session batches) | ✅ Phase 3 |
| Trends (`/trends`: TMDB day/week lists, all/movies/series, editorial top 3, match overlay) | ✅ Phase 10 |
| Custom lists (`/lists`, `/lists/:id`, "Listeye ekle" from Detail and Library) | ✅ Phase 11 |
| Following (`/following` member search + follows, `/users/:id` public profile with a shareable taste summary) | ✅ Phase 12 |
| Recommendation evaluation baseline (offline benchmark, personas, V2 acceptance criteria; no behaviour change) | ✅ Phase 13A |
| Taste Profile & Scoring V2 (`ContentEngineV2`, shadow/evaluation only; V1 still serves) | ✅ Phase 13B.1 |
| V2 candidate generation + re-ranking (`RecommenderV2`, shadow only; V1 still serves) | ✅ Phase 13B.2 |
| V2 hybrid composition policy (lanes + slots, attribution of deep profiles and already-evaluated titles; shadow only, V1 still serves) | ✅ Phase 13B.3 |
| V2 production preparation: Home exclusion rule, match display layer, impressions, snapshot lifecycle, shadow comparison (V1 still serves) | ✅ Phase 13C |
| Controlled shadow validation: deterministic user sampling, live kill switch, analytics / outcome attribution / data quality, calibration dataset, go/no-go criteria (V1 still serves) | ✅ Phase 13D |
| Account management & legal: change password (other sessions end), forgot/reset password (hashed one-time link by e-mail), display name, account deletion (cascade), data export, `/settings`, `/privacy`, `/terms`; e-mail abstraction with development console sender | ✅ Phase 14 |
| Ratings & reviews: 1–10 rating (implies watched), review write/edit/delete (one per member and title, spoiler flag), paginated reviews, community rating summary, review reports, Detail audience section, "Yorumlarım" on the profile | ✅ Phase 15 |
| "Nerede izlenir?": TMDB watch/providers for TR (subscription / free / ads / rent / buy, logos, TTL cache, JustWatch attribution); cast and crew cards open `/discover?person=` | ✅ Phase 16 |
| SEO Phase 1: permanent public URLs (`/film/{slug}-{id}`, `/dizi/{slug}-{id}`, 301 from `/movie/:id` and wrong slugs, real 404), title/description/canonical/Open Graph/Twitter/JSON-LD in the first response, `robots.txt`, sitemap index with separate film and series files (only adult-free, poster, overview, enriched titles), noindex for private/helper/parameterised pages and for the API | ✅ SEO Phase 1 |
| Trailers (`GET /media/{id}/trailer`: TMDB videos, YouTube only, Turkish first; web plays YouTube's privacy-enhanced embed on click, mobile opens YouTube) and person pages (`/kisi/{id}`, `GET /people/{id}`: portrait, roles, biography with en-US fallback, life line, titles from the catalog; cast cards and people search open it) | ✅ Trailers & People |
| Feed (`GET /feed`: reviews by followed members, on `/following` as "Son paylaşımlar"), notifications (`/notifications`, bell with unread count: new followers + followee reviews; read models over follows and reviews, nothing stored per recipient) and shared lists (owner toggles "Bağlantıyla paylaş"; `/liste/{id}` is readable without an account, read-only) | ✅ Feed, Notifications & Sharing |
| Second UI language, push notifications, Admin | Planned |

## Guests
CineMatch works without an account: Home, Keşfet, search, trends, title and person pages, trailers, "Bu akşam" and shared lists are open. An account is needed for anything that is saved or personal — the library, lists, Film Swipe (it records every decision), ratings, reviews, follows, notifications — and for match percentages, which are never shown to guests. A guest who opens a members-only area sees what it is for (web `MemberGate`, mobile `GuestGate`); a members-only action opens a sign-in prompt on the spot instead of redirecting. Someone who signed out or whose session expired goes to the login screen as before.

## Decisions to keep
- Reference screenshots (Home, Film Swipe) are the visual source of truth → `docs/DESIGN_SYSTEM.md`.
- Clean Architecture on the backend; feature-oriented frontend → `docs/ARCHITECTURE.md`.
- Provider-agnostic catalog: all external data enters through provider interfaces and the sync layer.
- Every user interaction is persisted twice: current state + append-only event (recommendation training data).
- UI language: Turkish (`lang="tr"`). API messages: English; clients localise.
- Dark theme first; light theme supported via tokens.

## Working agreements
- Reuse before creating; no duplicated components, DTOs, services, styles or rules.
- Strict TypeScript; zod at API boundaries; FluentValidation on the server.
- UTC timestamps; env-based config; no secrets in the repo.
- Keep docs short; update these three files instead of restating requirements in prompts.

## Catalog data
- Production: TMDB (tr-TR metadata, TMDB image CDN) via `Tmdb__ReadAccessToken`; ≈700 curated titles, refreshed daily in the background. TMDB terms require attribution ("This product uses the TMDB API but is not endorsed or certified by TMDB") — shown in the global footer (logo + "not endorsed or certified by TMDB").
- Titles TMDB has no Turkish name for and returns in a non-Latin script take the fallback-language (en-US) name at detail enrichment; listings never put the raw name back. Existing rows pick this up as their details go stale.
- Local fallback (no credentials): `apps/api/src/CineMatch.Infrastructure/Providers/Development/dev-catalog.json`, 30 titles with TMDB cross-references (merged into TMDB rows once credentials are added). Tests use fakes/fixtures only.
