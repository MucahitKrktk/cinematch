# Shadow validation (Phase 13D)

Source: `cinematch_eval` · period 2026-09-16 09:28 → 2026-09-30 09:28 UTC · minimum sample per figure: 30 (below it a figure is shown as `n/a (n=…)`).

> **REAL DATA: a restored copy of the development database. No signed-in recommendation traffic has been recorded yet, so every figure is n/a.**

> B3 is frozen and production still serves V1. Shadow V2 is never shown to a user: everything below about V2 is an **offline diagnostic**, never a click-through rate or a causal claim.

## 1. Shadow rollout design

| Setting (`Recommendations:Shadow:…`) | Meaning |
|---|---|
| `Enabled` | Master switch, **off by default**. Read live: setting it to `false` stops new comparisons at once, queued jobs are dropped, the snapshot is released within ~10 s. |
| `SampleRate` | Share of **users** (0–1). Default 0.05 — enabling shadow never means 100 %. |
| `SamplingSalt` | Cohort selector: a user is in the sample when `hash(salt, userId) < SampleRate`. Deterministic: the same user stays in (or out) across requests, restarts and instances; raising the rate only adds users; a new salt draws a different cohort. |
| `MaxJobAge` | A queued comparison older than this is dropped (state has moved on). |
| `RecordLists` | Also store what V2 would have suggested (user-linked, 30 days, cascades with the user) so later interactions can be checked against it; off = anonymous comparison rows only. |

**Recommended rollout** (nothing here enables anything automatically): start with `Enabled=true, SampleRate=0.01` for at least 7 days; move to 5 % only if every *Safety* criterion in section 7 passes; hold 5 % for 14 days; 25 % only with data-sufficiency criteria passing; no step to 100 % is proposed by this phase. Abort at any step by setting `Enabled=false` (no restart) — expected effect is immediate on new requests. Each step needs its own `shadow-validation` run on a restored copy or replica of the database.

## 2. Shadow analytics (0 stored comparison(s))

Comparison rows are anonymous, so they include every sampled request (test accounts cannot be removed from them; their share is counted in section 4).

| Surface | Evidence | Requests | V1 p50 / p95 ms | V2 shadow p50 / p95 ms | Top-K overlap mean (p50) | Rank corr. mean | Tail share | No-match share |
|---|---|---|---|---|---|---|---|---|
| All | All | 0 | n/a (n=0) | n/a (n=0) | n/a (n/a) | n/a | n/a | n/a |

Candidate-source distribution (mean share of the shadow list produced by each source; a title can have several):

| Surface | Evidence | Popular | Genre | Director | Cast | Attributes | Trend | Neighbor | Exploration |
|---|---|---|---|---|---|---|---|---|---|
| All | All | n/a | n/a | n/a | n/a | n/a | n/a | n/a | n/a |

By V2 profile confidence:

| Confidence | Requests | Overlap mean |
|---|---|---|
| 0–0.25 | 0 | n/a |
| 0.25–0.5 | 0 | n/a |
| 0.5–0.75 | 0 | n/a |
| 0.75–1 | 0 | n/a |

Snapshot versions used:

| Version | Requests | Share |
|---|---|---|
| – | 0 | – |

## 3. Outcome attribution

Interaction events joined to list items strictly after the moment the list was served, inside the window. **V1 rows are exposure outcomes** (the user saw the title). **V2 rows are a counterfactual diagnostic**: "did the user later engage with a title V2 would have suggested?" — V2 was never shown, so these are not click-through rates and say nothing causal. Only the paired-moment groups (same user, surface and moment) compare like with like; titles the user already had a state on before the moment, and items whose window is still open, are excluded.

### Window 24 h (as of 2026-09-30 09:28 UTC) — 0 served moment(s), 0 shadow moment(s), 0 paired

| Surface | Engine | Subset | Exposed? | Listed | Immature | Prior state | Eligible | Like / item | Dislike / item | Watchlist / item | Swipe like | Swipe dislike | Any outcome | Hours to first (p50 / p95) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All | v1 | all | yes | 0 | 0 | 0 | 0 | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) |
| All | v1 | paired-moments | yes | 0 | 0 | 0 | 0 | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) |
| All | v2-b3 | paired-moments | no (counterfactual) | 0 | 0 | 0 | 0 | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) |
| All | both | shared | yes | 0 | 0 | 0 | 0 | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) |
| All | v1 | only | yes | 0 | 0 | 0 | 0 | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) |
| All | v2-b3 | only | no (counterfactual) | 0 | 0 | 0 | 0 | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) |

### Window 168 h (as of 2026-09-30 09:28 UTC) — 0 served moment(s), 0 shadow moment(s), 0 paired

| Surface | Engine | Subset | Exposed? | Listed | Immature | Prior state | Eligible | Like / item | Dislike / item | Watchlist / item | Swipe like | Swipe dislike | Any outcome | Hours to first (p50 / p95) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All | v1 | all | yes | 0 | 0 | 0 | 0 | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) |
| All | v1 | paired-moments | yes | 0 | 0 | 0 | 0 | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) |
| All | v2-b3 | paired-moments | no (counterfactual) | 0 | 0 | 0 | 0 | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) |
| All | both | shared | yes | 0 | 0 | 0 | 0 | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) |
| All | v1 | only | yes | 0 | 0 | 0 | 0 | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) |
| All | v2-b3 | only | no (counterfactual) | 0 | 0 | 0 | 0 | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) | n/a (n=0) |

## 4. Data-quality guardrails

Traffic left out of user-linked figures: 0 test account(s) (e-mail suffix rule, nothing printed), 0 request-rate outlier(s). Groups too small to show a rate: 28 of 28.

| Check | Value | Limit | Status | Note |
|---|---|---|---|---|
| Duplicate impressions (same user, title, surface, moment) | n/a (n=0) | ≤ 0.5 % | InsufficientData | a retry or double write would inflate counts |
| Impression lists dropped (queue full) | n/a (n=0) | ≤ 1.0 % | InsufficientData | dropped lists are missing impressions |
| Shadow requests dropped (queue full) | n/a (n=0) | ≤ 1.0 % | InsufficientData | sampled requests that got no comparison |
| Shadow jobs stale (older than MaxJobAge) | n/a (n=0) | ≤ 2.0 % | InsufficientData | the backlog was too long for the comparison to be meaningful |
| Shadow requests without a snapshot | n/a (n=0) | ≤ 5.0 % | InsufficientData | expected only right after startup or a first build |
| Shadow jobs failed | n/a (n=0) | ≤ 1.0 % | InsufficientData | errors while computing or storing a comparison |
| Observer failures (counted) | n/a (n=0) | ≤ 0.0 % | Pass | the measurement hook must never fail |
| Served items already evaluated before the moment (interaction-before-impression) | n/a (n=0) | – | Info | excluded from outcome rates; Home hides most of them by rule, Discover "Sana özel" does not |

## 5. Operational metrics

### From the stored health samples

0 sample(s) covering 0.0 h.

| Metric | Value |
|---|---|
| Shadow drop rate (queue full) | n/a (n=0) |
| Shadow sampled requests without snapshot | n/a (n=0) |
| Shadow stale jobs | n/a (n=0) |
| Shadow job failures | n/a (n=0) |
| Shadow jobs completed | n/a (n=0) |
| Impression lists dropped | n/a (n=0) |
| Impression write failures | n/a (n=0) |
| Observer failures | 0 |
| Deepest queues (shadow / impressions) | 0 / 0 |
| Managed heap MB (min / p50 / p95) | n/a (n=0) |
| Snapshot titles / rebuilds / failed rebuilds | – / 0 / 0 |

### Load test (12K perf database, real services and workers in process)

Same request script per row (Home 50 %, Swipe 30 %, "Sana özel" 20 %, many users), mean of the rounds. Database figures are `pg_stat_database` deltas per request (they include the script's own queries; compare rows).

| Scenario | Configuration | Runs | Request p50 / p95 ms | DB xacts / req | DB tuples returned / req | DB tuples inserted / req | DB buffer hits / req | Shadow queued / completed | Dropped | Stale | Failed | Queue max (shadow / impr.) | Shadow job p50 / p95 ms | Snapshot MB |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| burst (closed loop) | shadow 100 % | 3 | 97.6 / 224.1 | 20.4 | 59296 | 21.3 | 3230 | 471 / 471 | 1029 | 0 | 0 | 256 / 117 | 4.5 / 36.5 | 28 |
| burst (closed loop) | shadow 5 % | 3 | 83.7 / 152.0 | 18.9 | 59610 | 17.1 | 3155 | 76 / 76 | 0 | 0 | 0 | 2 / 133 | 17.6 / 44.1 | 27 |
| burst (closed loop) | shadow off | 3 | 76.1 / 138.5 | 19.4 | 62338 | 16.5 | 3273 | 0 / 0 | 0 | 0 | 0 | 0 / 124 | 0.0 / 0.0 | 0 |
| paced 25 req/s | shadow 100 % | 3 | 17.2 / 75.6 | 24.5 | 59147 | 33.9 | 3479 | 1000 / 1000 | 0 | 0 | 0 | 17 / 21 | 3.3 / 10.9 | 28 |
| paced 25 req/s | shadow 100 % (showcase) | 1 | 15.5 / 36.3 | 24.8 | 59555 | 33.6 | 3510 | 1000 / 1000 | 0 | 0 | 0 | 0 / 0 | 2.8 / 5.9 | 28 |
| paced 25 req/s | shadow 5 % | 3 | 18.7 / 67.5 | 19.5 | 61570 | 17.7 | 3260 | 49 / 49 | 0 | 0 | 0 | 1 / 23 | 4.4 / 13.2 | 27 |
| paced 25 req/s | shadow off | 3 | 20.6 / 101.9 | 18.7 | 60063 | 16.4 | 3164 | 0 / 0 | 0 | 0 | 0 | 0 / 22 | 0.0 / 0.0 | 0 |

## 6. Real-data sufficiency

Served (V1) impressions in the period: 0 items in 0 list(s) from 0 user(s) — 0.0 lists/day.

| Evidence bucket | Share of served lists | Comparisons/day at 1 % | at 5 % | at 25 % | at 100 % | Days to 300 comparisons at 5 % |
|---|---|---|---|---|---|---|
| 0 | n/a | 0.0 | 0.0 | 0.0 | 0.0 | no traffic |
| 1–9 | n/a | 0.0 | 0.0 | 0.0 | 0.0 | no traffic |
| 10–49 | n/a | 0.0 | 0.0 | 0.0 | 0.0 | no traffic |
| 50+ | n/a | 0.0 | 0.0 | 0.0 | 0.0 | no traffic |

Projection assumes today's traffic and evidence mix stay the same; with no traffic the days are undefined.

### Match-calibration dataset (collect only — nothing is fitted, no percentage is produced)

Rows (one per served item): 0, from 0 pseudonymous user key(s); usable (window over, no prior state): 0; usable in V2's *confident* state: 0 with 0 later likes. Fitting bar (mirrors `MatchCalibrationTable.Assess`): ≥ 10000 confident rows and ≥ 250 positives → **not enough, keep collecting** (0 % of rows, 0 % of positives).

## 7. Go / no-go for a limited V2 rollout

**Verdict: NOT ENOUGH DATA — keep the shadow sample running**

| Group | Criterion | Requirement | Measured | Status |
|---|---|---|---|---|
| Safety | Shadow job failure rate | ≤ 1 % (n ≥ 30) | n/a (n=0) | InsufficientData |
| Safety | Shadow drop rate (queue full) | ≤ 1 % (n ≥ 30) | n/a (n=0) | InsufficientData |
| Safety | Stale shadow jobs | ≤ 2 % (n ≥ 30) | n/a (n=0) | InsufficientData |
| Safety | Sampled requests without a snapshot | ≤ 5 % (n ≥ 30) | n/a (n=0) | InsufficientData |
| Safety | Impression lists dropped | ≤ 1 % (n ≥ 30) | n/a (n=0) | InsufficientData |
| Safety | Impression write failures | ≤ 1 % (n ≥ 30) | n/a (n=0) | InsufficientData |
| Safety | Observer failures | = 0 | 0 | InsufficientData |
| Safety | Shadow queue depth | peak ≤ 50 % of 256 | peak 0 | InsufficientData |
| Safety | V2 shadow latency (incl. loading the user's state) | p95 < 150 ms | n=0 (< 30) | InsufficientData |
| Safety | Request latency with shadow on vs off (paced load test, worst-case 100 % sampling) | p50 ≤ +2 ms; p95 ≤ +120 ms (twice the noise, at least 10) and noise sd ≤ 25 ms to be resolvable | p50 -3.4 ms, p95 -26.3 ms, noise sd 60 ms — too noisy to resolve p95 | InsufficientData |
| Safety | V2 snapshot memory | ≤ 100 MB | 27 MB | Pass |
| Data | Comparisons with evidence 1–9 | ≥ 300 | 0 | InsufficientData |
| Data | Comparisons with evidence 10–49 | ≥ 300 | 0 | InsufficientData |
| Data | Comparisons with evidence 50+ | ≥ 300 | 0 | InsufficientData |
| Data | Days of health coverage | ≥ 14 days | 0.0 days | InsufficientData |
| Data | Mature eligible V2-only suggestions with later likes | ≥ 2000 items and ≥ 50 likes | 0 items, 0 likes | InsufficientData |
| Behaviour | Cold start: V2 shows no personal match | ≥ 99 % of cold-start titles unlabelled | n=0 | InsufficientData |
| Context (not a gate) | Later-like rate: V2-only suggestions (never shown) vs V1-only titles (shown) | context only | V2-only n/a (n=0) vs V1-only n/a (n=0) | Info |
| Context (not a gate) | Under saturation (closed-loop burst, all workers busy) with shadow 5 % | context only | request p50 +7.6 ms (+10%), 0 % of shadow jobs dropped by the full queue | Info |
| Context (not a gate) | Under saturation (closed-loop burst, all workers busy) with shadow 100 % | context only | request p50 +21.5 ms (+28%), 69 % of shadow jobs dropped by the full queue | Info |

The counterfactual comparison is context only. "Go" here means "safe and measurable enough to design a controlled exposure test", never "V2 is better": only exposing V2 to real users, with a proper experiment, can show that.
