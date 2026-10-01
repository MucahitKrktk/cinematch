# Recommendation evaluation (offline benchmark)

Measures recommendation engines **offline**, on isolated data, before anything reaches users. Phase 13A recorded the
V1 baseline; V2 must meet [ACCEPTANCE.md](ACCEPTANCE.md) against it. Production code and behaviour are untouched: this
project only *calls* the production recommendation code.

## What is measured

| | |
|---|---|
| Engine | `V1Recommender` runs the production pipeline in-process: the real `UserMediaInteraction` aggregate (domain rules), `TasteProfile.WeightOf`, `TasteProfileService.ToProfile`, `HeuristicRecommendationEngine`, `SwipeMix`. Only the candidate policies of Home / Swipe / "Sana özel" are restated; `EvaluatorParityTests` (integration) proves they match the API exactly. `PopularityRecommender` is a reference, not a candidate. |
| Split | Per user, temporal: first 80 % of interactions = history; titles first met in the last 20 % = test (liked/favourited = relevant, disliked = negative). Titles seen in the history never count. |
| Accuracy | Recall@10/@20, NDCG@10, HitRate@10, NegativeHit@10 (share of users whose top 10 contains a held-out dislike). |
| Beyond accuracy | Intra-list diversity (genre 1 − Jaccard), catalog coverage, popularity percentile + exposure Gini, novelty (−log2 share of users who interacted), match % distribution (min/median/p90/max) and calibration (later-liked rate per match % bucket), share of relevant titles inside the 500-title candidate pool (recall ceiling of any top-500 policy). |
| Significance | Paired bootstrap (2,000 resamples, fixed seed) of per-user ΔNDCG@10 on identical splits. |
| Levels | Same heavy users and test window (interactions 500–560); history truncated to 0 / 5 / 10 / 20 / 50 / 500 interactions. |
| Personas | `PersonaSuite`: 15 product checks on 9 deterministic personas; expectations are engine-agnostic. |
| Latency | Production services (same DI as the API, a fresh scope per call) in-process on the 12K perf database; p50/p95/max over 40 runs after 3 warm-ups. |

## Datasets

| Name | Source | Notes |
|---|---|---|
| `synthetic-12k` | `SyntheticDataset` (seed 20260925) | 12,000 titles, 2,062 users with latent tastes (genre, favourite director, era, type, quality, noise). The latent model is **frozen** with the V1 baseline and documented in the class. |
| `real-copy` | disposable copy of the real database | Read in a READ ONLY transaction; the loader refuses a database named `cinematch`. Few eligible users today → informational. |
| `perf-random` | `tests/perf/seed-perf.sql` | Random interactions: no engine should find signal here (leakage check). |

## Running (from `apps/api`)

```sh
# pure / in-memory
dotnet run -c Release --project tests/CineMatch.Evaluation -- synthetic      # → baselines/v1-synthetic.json
dotnet run -c Release --project tests/CineMatch.Evaluation -- levels         # → baselines/v1-levels.json
dotnet run -c Release --project tests/CineMatch.Evaluation -- compare        # → baselines/v1-significance.json
dotnet run -c Release --project tests/CineMatch.Evaluation -- personas       # add --write-baseline to re-record

# isolated databases (never the real one)
docker compose exec -T db psql -U cinematch -d postgres -c "CREATE DATABASE cinematch_eval"
docker compose exec -T db pg_dump -U cinematch -Fc cinematch | docker compose exec -T db pg_restore -U cinematch -d cinematch_eval --no-owner
dotnet run -c Release --project tests/CineMatch.Evaluation -- db --conn "Host=localhost;Port=55432;Database=cinematch_eval;Username=cinematch;Password=…" --name real-copy
# 12K perf database: see tests/perf/README.md (migrate with `dotnet ef database update` + seed-perf.sql)
dotnet run -c Release --project tests/CineMatch.Evaluation -- db --conn "…;Database=cinematch_perf" --name perf-random
dotnet run -c Release --project tests/CineMatch.Evaluation -- latency --conn "…;Database=cinematch_perf"
docker compose exec -T db psql -U cinematch -d postgres -c "DROP DATABASE cinematch_eval"

dotnet run -c Release --project tests/CineMatch.Evaluation -- report         # → baselines/BASELINE.md
```

### Home rule (Phase 13C)

Since Phase 13C the Home "Senin için önerilenler" row hides titles the user watched, disliked, liked (favorites included) or rated;
watchlist stays. V1 (production), the evaluator and V2 share that rule (`HomeExclusion`). The 13A baseline commands and the
`RecommendationBaselineTests` pin keep the **legacy** rule (watched / disliked only) so the frozen baseline is unchanged. The V2 commands
below take `--home-exclusion legacy|current` (default `current`) and `--prefix` (default `v4` for current, `v3` for legacy): the archived
13B.3 run is `v3-*` (legacy) and re-running with `--home-exclusion legacy` reproduces it exactly; the after-the-change run is `v4-*` /
`V4_REPORT.md`. Other 13C commands: `match-calibration` (`MATCH_CALIBRATION_REPORT.md`) and `snapshot-lifecycle --conn` (probe / build cost,
retained memory, reader latency during a rebuild).

### Shadow validation (Phase 13D)

Run against a restored copy or a replica (the tools refuse a database named `cinematch`; they only read, except `shadow-loadtest`, which truncates the measurement tables of its disposable perf database):

```sh
dotnet run -c Release --project tests/CineMatch.Evaluation -- shadow-loadtest --conn "…;Database=cinematch_perf"     # off / 5 % / 100 %, paced and burst; DB load, queues, drops, memory → shadow-loadtest.json, then a kept "showcase" run
dotnet run -c Release --project tests/CineMatch.Evaluation -- shadow-validation --conn "…;Database=cinematch_eval" [--days 14] [--windows 24,168] [--min-sample 30] [--dataset rows.jsonl] [--report NAME.md] [--include-test-accounts]
```

`shadow-validation` writes the report (rollout design, analytics, outcome attribution, data quality, operational metrics, real-data sufficiency, go / no-go) and, with `--dataset`, the match-calibration dataset (JSON lines, pseudonymous keys). `--include-test-accounts` is only for dry runs on synthetic traffic.

### V2 (shadow engine, Phases 13B.1–13B.3)

V2 commands write their own files and never rewrite the V1 baselines. `B1` (13B.1), `B2` (13B.2) and `B3` (13B.3, current)
are the same code base under different `EngineV2Options` presets and reproduce their archived runs exactly (`b1-*`/`b2-*`
files, `V2B1_REPORT.md`, `V2B2_REPORT.md`). B3 ablations: `B3-hybrid` (= 13B.2 composition), `B3-coreScale`, `B3-floor`,
`B3-explore` (exploration slot), `B3-diversity` (diversity slot).

```sh
dotnet run -c Release --project tests/CineMatch.Evaluation -- v3             # V1 / popularity / B1 / B2 / B3 + ablations, bootstrap, calibration → v3-synthetic.json
dotnet run -c Release --project tests/CineMatch.Evaluation -- v3-levels      # → v3-levels.json
dotnet run -c Release --project tests/CineMatch.Evaluation -- v3-personas    # → persona-v3.json
dotnet run -c Release --project tests/CineMatch.Evaluation -- v3-analysis    # existing-interaction shares, what-if exclusion, deep-profile attribution → v3-analysis.json
dotnet run -c Release --project tests/CineMatch.Evaluation -- v3-slots       # lane/slot hit rates, B3 sensitivity, family diagnostics, affinity deciles → v3-slots.json
dotnet run -c Release --project tests/CineMatch.Evaluation -- v3-director    # diagnostic for the director-fan persona (prints only)
dotnet run -c Release --project tests/CineMatch.Evaluation -- v3-db --conn "…;Database=cinematch_eval" --name real-copy
dotnet run -c Release --project tests/CineMatch.Evaluation -- v3-db --conn "…;Database=cinematch_perf" --name perf-random
dotnet run -c Release --project tests/CineMatch.Evaluation -- v3-latency --conn "…;Database=cinematch_perf"
dotnet run -c Release --project tests/CineMatch.Evaluation -- v3-report      # → baselines/V3_REPORT.md (incl. ACCEPTANCE gates for B1/B2/B3)
```

Notes: a V2 recommendation without enough evidence carries no match % (`MatchClaimed = false`, shown as 0); calibration
counts those as "no claim". The synthetic catalog has no vote counts (frozen generator), so the vote-aware prior only
acts on database datasets. V2 latency is measured on `V2Shadow` (the V2 path read from the application tables) with
a per-catalog feature snapshot, plus a per-call database-load reference mode.

## Guards in `dotnet test`

- `RecommendationBaselineTests` (unit): V1 must reproduce `baselines/persona-baseline.v1.json` exactly — including the
  checks it fails — and the synthetic dataset must be identical on every build.
- `EvaluatorParityTests` (integration): the evaluator's V1 equals the API's Home, "Sana özel" and Swipe output, and the
  evaluator's V2 equals `V2Shadow` read from the application tables (titles, order, match %, exploration, sources).
- `ContentEngineV2Tests` (unit): V2 signal coefficients, skip/watchlist/Tonight semantics, shrinkage, decay, IDF,
  continuous confidence, no-claim cold start, vote-aware prior.
- `RecommenderV2Tests` (unit): saturation, multi-source candidates, fixed-pool fallback, 3-skip exclusion on every
  generation, daily seed, 13B.2 genre cap / exploration / taste slot, determinism.
- `HybridComposerV2Tests` (unit): slot pattern, relevance/diversity/exploration slots, relevance floors, tail lane, genre
  cap, ablation switches, core-scale ranking, generation presets.

A behaviour change therefore fails CI until the baseline is regenerated on purpose (`personas --write-baseline`) and
the diff is reviewed.

## Rules (keep the benchmark honest)

1. The synthetic generator, splits, metrics and persona expectations are frozen for the V1 → V2 comparison. Changing any
   of them requires re-running **both** engines and recording why.
2. No engine may read the generator's latent parameters, the test splits or persona internals.
3. Personas record failures as failures; nothing is skipped or special-cased per engine.
4. The real database is never evaluated in place and never written.
