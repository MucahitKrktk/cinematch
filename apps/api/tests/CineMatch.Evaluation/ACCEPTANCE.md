# V2 acceptance criteria (derived from the V1 baseline, Phase 13A)

V2 ships only if **every gating criterion** holds on the frozen benchmark (see README rules). Reference numbers are
V1's, from `baselines/` (synthetic-12k, Home surface unless stated).

## Gating

| # | Criterion | V1 baseline | V2 must reach |
|---|---|---|---|
| A1 | NDCG@10, significantly better than V1 | 0.0111 | ≥ 0.0139 (+25 %) **and** 95 % paired-bootstrap CI of Δ(V2 − V1) > 0 |
| A2 | Significantly better than plain popularity | Δ vs popularity +0.0005, CI [−0.0023, +0.0035] — V1 is *not* distinguishable from popularity | CI of Δ(V2 − Popularity) > 0 |
| A3 | Recall@20 / HitRate@10 do not drop | 0.0208 / 0.070 | ≥ V1 |
| A4 | Negative hits do not increase (Home and Swipe) | 0.000 / 0.001 | ≤ V1 + 0.005 on each surface |
| A5 | Diversity does not drop | ILD@10 0.715 | ≥ 0.705 |
| A6 | Catalog coverage does not drop | 1.91 % | ≥ 1.91 % |
| A7 | Popularity bias does not worsen | pop. percentile 98.3, Gini 0.996, novelty 5.65 | percentile ≤ 98.3, Gini ≤ 0.996, novelty ≥ 5.65 |
| A8 | Latency | worst p95 64.8 ms (Swipe, 2,644 interactions) | p95 < 150 ms on every surface and perf user (0 / 8 / 297 / 2,644 interactions) |
| A9 | Personas: no regression | 8 / 15 pass | every check V1 passes still passes |
| A10 | Personas: V1's key failures fixed | fail | pass: `cold-start/no-personal-claim`, `director-fan/other-films-surface`, `five-drama-dislikes/drama-not-wiped`, `repeated-skip/home-respects-skips`, `heavy-user/still-explores`; total ≥ 13 / 15 |
| A11 | Match % means something | calibration not monotonic (70–79: 0.47 %, 80–89: 0.19 %, 90–99: 0.77 % later liked); 0 signals → median top-10 match 93 | later-liked rate strictly increases across populated buckets (≥ 100 items) and median top-10 match at 0 signals ≤ 70 |
| A12 | Deep profiles pay off | levels NDCG@10: 5 → 0.0257, 50 → 0.0241, 500 → 0.0244 | at 50 and 500 signals ≥ 1.25 × V1; at 5 signals ≥ V1 (no cold-start regression) |
| A13 | No signal from noise (leakage guard) | perf-random NDCG@10 0.0014 vs popularity 0.0010 | not significantly different from popularity (CI of Δ includes 0) |
| A14 | Production parity | evaluator ≡ API | `EvaluatorParityTests` extended to V2 passes |

## Informational (reported, not gating)

- Real-data copy: only 13 users have a usable hold-out today, so its numbers are too noisy to gate on. V2 must run on it,
  must not be lower than V1 on HitRate@10 / NDCG@10, and the numbers are recorded for when real traffic grows.
- The synthetic tastes contain director / era / type components V1 cannot use, so V1 has headroom there by design;
  A2, A5–A7, A9 and A13 exist so that V2 cannot win by exploiting that alone or by trading away diversity or coverage.

## Known benchmark limitations (recorded in Phase 13C)

The gates above and their results are unchanged and nothing was redefined so that V2 would pass. Two gates measure something
the benchmark cannot resolve; they are documented here as limitations of the benchmark, not as defects of an engine.

- **A10 `director-fan/other-films-surface` (fails for B1, B2 and B3).** The persona likes the four most popular films of a director
  and expects "the rest of that director's films" — but it counts only the five further films that happen to sit inside the 1,500
  most popular titles (rated 5.9–7.0). The director has 25 films in the catalog; the other 16, including better-rated ones (popularity
  ranks 1,932–9,403), do not count. Measured in 13B.3 (`v3-director`): B2 put a 7.6-rated film of the same director at #15
  (popularity rank 2,175) — not counted; B3 lists only the already-liked film at #1. An engine that ranks by relevance cannot be
  expected to lift five mid-rated films above hundreds of better candidates, and none was tuned to. The check stays FAIL.
- **A12 signal depth (fails for B1, B2 and B3).** The level protocol has 62 users (those with at least 560 interactions). Every paired
  bootstrap interval of V2 − V1 at 5 / 50 / 500 signals includes 0, so the gate cannot tell engines apart at these depths. It also
  scores as misses (a) titles the user met in interactions the engine does not see (15–26 % of the top 10 at 5 / 50 signals, 89–100 %
  of them liked by the user) and (b) titles the user already evaluated (at 500 signals 42 % of B3's top 10, 19.5 % of V1's — before the
  Phase 13C Home rule). 13B.3 attribution showed the personal signal informative (AUC 0.58 → 0.68 → 0.72 with evidence) and the blend
  weight near its optimum at 50 / 500 signals; with those titles removed B3 scores above V1. The check stays FAIL until a protocol with
  enough users (or an online comparison) exists.
- **Gate references.** Thresholds quote the V1 baseline measured under the pre-13C Home rule (watched / disliked hidden). Since Phase 13C
  every engine also hides liked, favorited and rated titles on Home; the thresholds were not moved, paired-bootstrap gates compare with V1
  under the same rule, and `V4_REPORT.md` shows before and after side by side.

