# Shadow validation (Phase 13D)

Source: `cinematch_perf` · period 2026-09-29 09:28 → 2026-09-30 09:28 UTC · minimum sample per figure: 30 (below it a figure is shown as `n/a (n=…)`).

> **DRY RUN on the disposable 12K perf database: the traffic is generated and the follow-up interactions are INVENTED (6 % likes / 2 % dislikes of served titles, 3 % likes of unshown suggestions). It validates the tooling end to end and says nothing about V1 or V2.**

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

## 2. Shadow analytics (1000 stored comparison(s))

Comparison rows are anonymous, so they include every sampled request (test accounts cannot be removed from them; their share is counted in section 4).

| Surface | Evidence | Requests | V1 p50 / p95 ms | V2 shadow p50 / p95 ms | Top-K overlap mean (p50) | Rank corr. mean | Tail share | No-match share |
|---|---|---|---|---|---|---|---|---|
| All | All | 1000 | 14 / 34 | 3 / 6 | 0.24 (0.20) | 0.26 | 46 % | 1 % |
| All | 0 | 1 | n/a (n=1) | n/a (n=1) | n/a (n/a) | n/a | n/a | n/a |
| All | 1–9 | 206 | 12 / 25 | 2 / 4 | 0.41 (0.40) | 0.33 | 42 % | 6 % |
| All | 10–49 | 330 | 13 / 32 | 3 / 5 | 0.23 (0.20) | 0.27 | 47 % | 0 % |
| All | 50+ | 463 | 15 / 40 | 3 / 7 | 0.17 (0.17) | 0.18 | 47 % | 0 % |
| Home | All | 500 | 14 / 32 | 3 / 5 | 0.25 (0.20) | 0.28 | 36 % | 2 % |
| Home | 0 | 1 | n/a (n=1) | n/a (n=1) | n/a (n/a) | n/a | n/a | n/a |
| Home | 1–9 | 100 | 12 / 22 | 2 / 4 | 0.44 (0.40) | 0.31 | 33 % | 8 % |
| Home | 10–49 | 162 | 12 / 32 | 3 / 4 | 0.26 (0.30) | 0.26 | 36 % | 0 % |
| Home | 50+ | 237 | 15 / 39 | 3 / 7 | 0.17 (0.20) | 0.23 | 37 % | 0 % |
| Swipe | All | 300 | 14 / 33 | 3 / 6 | 0.14 (0.10) | 0.27 | 75 % | 1 % |
| Swipe | 1–9 | 64 | 12 / 24 | 2 / 4 | 0.27 (0.25) | 0.33 | 66 % | 5 % |
| Swipe | 10–49 | 108 | 14 / 52 | 3 / 7 | 0.12 (0.10) | 0.36 | 74 % | 0 % |
| Swipe | 50+ | 128 | 15 / 34 | 3 / 6 | 0.10 (0.10) | 0.08 | 80 % | 0 % |
| ForYou | All | 200 | 14 / 37 | 3 / 7 | 0.35 (0.33) | 0.24 | 27 % | 1 % |
| ForYou | 1–9 | 42 | 13 / 35 | 3 / 4 | 0.54 (0.56) | 0.38 | 26 % | 5 % |
| ForYou | 10–49 | 60 | 12 / 24 | 3 / 6 | 0.35 (0.38) | 0.23 | 27 % | 0 % |
| ForYou | 50+ | 98 | 16 / 88 | 3 / 8 | 0.27 (0.29) | 0.19 | 27 % | 0 % |

Candidate-source distribution (mean share of the shadow list produced by each source; a title can have several):

| Surface | Evidence | Popular | Genre | Director | Cast | Attributes | Trend | Neighbor | Exploration |
|---|---|---|---|---|---|---|---|---|---|
| All | All | 54 % | 51 % | 0 % | 0 % | 22 % | 0 % | 16 % | 4 % |
| All | 0 | n/a | n/a | n/a | n/a | n/a | n/a | n/a | n/a |
| All | 1–9 | 58 % | 62 % | 0 % | 0 % | 8 % | 0 % | 11 % | 5 % |
| All | 10–49 | 53 % | 54 % | 0 % | 0 % | 20 % | 0 % | 17 % | 4 % |
| All | 50+ | 53 % | 43 % | 0 % | 0 % | 29 % | 0 % | 18 % | 3 % |

By V2 profile confidence:

| Confidence | Requests | Overlap mean |
|---|---|---|
| 0–0.25 | 20 | n/a |
| 0.25–0.5 | 210 | 0.39 |
| 0.5–0.75 | 210 | 0.22 |
| 0.75–1 | 560 | 0.18 |

Snapshot versions used:

| Version | Requests | Share |
|---|---|---|
| `11880:639263550594211720:639263550594211720:639263550611613290:` | 1000 | 100.0 % |

## 3. Outcome attribution

Interaction events joined to list items strictly after the moment the list was served, inside the window. **V1 rows are exposure outcomes** (the user saw the title). **V2 rows are a counterfactual diagnostic**: "did the user later engage with a title V2 would have suggested?" — V2 was never shown, so these are not click-through rates and say nothing causal. Only the paired-moment groups (same user, surface and moment) compare like with like; titles the user already had a state on before the moment, and items whose window is still open, are excluded.

### Window 0.25 h (as of 2026-09-30 09:28 UTC) — 1000 served moment(s), 1000 shadow moment(s), 1000 paired

| Surface | Engine | Subset | Exposed? | Listed | Immature | Prior state | Eligible | Like / item | Dislike / item | Watchlist / item | Swipe like | Swipe dislike | Any outcome | Hours to first (p50 / p95) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All | v1 | all | yes | 15800 | 0 | 739 | 15061 | 7.14 % [6.7 %–7.6 %] (1076/15061) | 2.21 % [2.0 %–2.5 %] (333/15061) | 0.00 % [0.0 %–0.0 %] (0/15061) | 2.66 % [2.4 %–2.9 %] (401/15061) | 0.81 % [0.7 %–1.0 %] (122/15061) | 9.31 % [8.9 %–9.8 %] (1402/15061) | 0.1 / 0.2 |
| All | v1 | paired-moments | yes | 15800 | 0 | 739 | 15061 | 7.14 % [6.7 %–7.6 %] (1076/15061) | 2.21 % [2.0 %–2.5 %] (333/15061) | 0.00 % [0.0 %–0.0 %] (0/15061) | 2.66 % [2.4 %–2.9 %] (401/15061) | 0.81 % [0.7 %–1.0 %] (122/15061) | 9.31 % [8.9 %–9.8 %] (1402/15061) | 0.1 / 0.2 |
| All | v2-b3 | paired-moments | no (counterfactual) | 15800 | 0 | 447 | 15353 | 4.36 % [4.0 %–4.7 %] (669/15353) | 0.48 % [0.4 %–0.6 %] (74/15353) | 0.00 % [0.0 %–0.0 %] (0/15353) | 0.42 % [0.3 %–0.5 %] (64/15353) | 0.11 % [0.1 %–0.2 %] (17/15353) | 4.83 % [4.5 %–5.2 %] (741/15353) | 0.1 / 0.2 |
| All | both | shared | yes | 3811 | 0 | 177 | 3634 | 7.21 % [6.4 %–8.1 %] (262/3634) | 2.04 % [1.6 %–2.5 %] (74/3634) | 0.00 % [0.0 %–0.1 %] (0/3634) | 1.76 % [1.4 %–2.2 %] (64/3634) | 0.47 % [0.3 %–0.7 %] (17/3634) | 9.19 % [8.3 %–10.2 %] (334/3634) | 0.1 / 0.2 |
| All | v1 | only | yes | 11989 | 0 | 562 | 11427 | 7.12 % [6.7 %–7.6 %] (814/11427) | 2.27 % [2.0 %–2.6 %] (259/11427) | 0.00 % [0.0 %–0.0 %] (0/11427) | 2.95 % [2.7 %–3.3 %] (337/11427) | 0.92 % [0.8 %–1.1 %] (105/11427) | 9.35 % [8.8 %–9.9 %] (1068/11427) | 0.1 / 0.2 |
| All | v2-b3 | only | no (counterfactual) | 11989 | 0 | 270 | 11719 | 3.47 % [3.2 %–3.8 %] (407/11719) | 0.00 % [0.0 %–0.0 %] (0/11719) | 0.00 % [0.0 %–0.0 %] (0/11719) | 0.00 % [0.0 %–0.0 %] (0/11719) | 0.00 % [0.0 %–0.0 %] (0/11719) | 3.47 % [3.2 %–3.8 %] (407/11719) | 0.1 / 0.2 |
| Home | v1 | all | yes | 5000 | 0 | 225 | 4775 | 7.75 % [7.0 %–8.5 %] (370/4775) | 2.43 % [2.0 %–2.9 %] (116/4775) | 0.00 % [0.0 %–0.1 %] (0/4775) | 0.00 % [0.0 %–0.1 %] (0/4775) | 0.00 % [0.0 %–0.1 %] (0/4775) | 10.12 % [9.3 %–11.0 %] (483/4775) | 0.1 / 0.2 |
| Home | v1 | paired-moments | yes | 5000 | 0 | 225 | 4775 | 7.75 % [7.0 %–8.5 %] (370/4775) | 2.43 % [2.0 %–2.9 %] (116/4775) | 0.00 % [0.0 %–0.1 %] (0/4775) | 0.00 % [0.0 %–0.1 %] (0/4775) | 0.00 % [0.0 %–0.1 %] (0/4775) | 10.12 % [9.3 %–11.0 %] (483/4775) | 0.1 / 0.2 |
| Home | v2-b3 | paired-moments | no (counterfactual) | 5000 | 0 | 128 | 4872 | 4.74 % [4.2 %–5.4 %] (231/4872) | 0.64 % [0.4 %–0.9 %] (31/4872) | 0.00 % [0.0 %–0.1 %] (0/4872) | 0.00 % [0.0 %–0.1 %] (0/4872) | 0.00 % [0.0 %–0.1 %] (0/4872) | 5.38 % [4.8 %–6.0 %] (262/4872) | 0.1 / 0.2 |
| Home | both | shared | yes | 1269 | 0 | 50 | 1219 | 7.79 % [6.4 %–9.4 %] (95/1219) | 2.54 % [1.8 %–3.6 %] (31/1219) | 0.00 % [0.0 %–0.3 %] (0/1219) | 0.00 % [0.0 %–0.3 %] (0/1219) | 0.00 % [0.0 %–0.3 %] (0/1219) | 10.34 % [8.8 %–12.2 %] (126/1219) | 0.1 / 0.2 |
| Home | v1 | only | yes | 3731 | 0 | 175 | 3556 | 7.73 % [6.9 %–8.7 %] (275/3556) | 2.39 % [1.9 %–2.9 %] (85/3556) | 0.00 % [0.0 %–0.1 %] (0/3556) | 0.00 % [0.0 %–0.1 %] (0/3556) | 0.00 % [0.0 %–0.1 %] (0/3556) | 10.04 % [9.1 %–11.1 %] (357/3556) | 0.1 / 0.2 |
| Home | v2-b3 | only | no (counterfactual) | 3731 | 0 | 78 | 3653 | 3.72 % [3.2 %–4.4 %] (136/3653) | 0.00 % [0.0 %–0.1 %] (0/3653) | 0.00 % [0.0 %–0.1 %] (0/3653) | 0.00 % [0.0 %–0.1 %] (0/3653) | 0.00 % [0.0 %–0.1 %] (0/3653) | 3.72 % [3.2 %–4.4 %] (136/3653) | 0.1 / 0.2 |
| Swipe | v1 | all | yes | 6000 | 0 | 266 | 5734 | 6.99 % [6.4 %–7.7 %] (401/5734) | 2.13 % [1.8 %–2.5 %] (122/5734) | 0.00 % [0.0 %–0.1 %] (0/5734) | 6.99 % [6.4 %–7.7 %] (401/5734) | 2.13 % [1.8 %–2.5 %] (122/5734) | 9.09 % [8.4 %–9.9 %] (521/5734) | 0.1 / 0.2 |
| Swipe | v1 | paired-moments | yes | 6000 | 0 | 266 | 5734 | 6.99 % [6.4 %–7.7 %] (401/5734) | 2.13 % [1.8 %–2.5 %] (122/5734) | 0.00 % [0.0 %–0.1 %] (0/5734) | 6.99 % [6.4 %–7.7 %] (401/5734) | 2.13 % [1.8 %–2.5 %] (122/5734) | 9.09 % [8.4 %–9.9 %] (521/5734) | 0.1 / 0.2 |
| Swipe | v2-b3 | paired-moments | no (counterfactual) | 6000 | 0 | 128 | 5872 | 4.31 % [3.8 %–4.9 %] (253/5872) | 0.29 % [0.2 %–0.5 %] (17/5872) | 0.00 % [0.0 %–0.1 %] (0/5872) | 1.09 % [0.9 %–1.4 %] (64/5872) | 0.29 % [0.2 %–0.5 %] (17/5872) | 4.58 % [4.1 %–5.1 %] (269/5872) | 0.1 / 0.2 |
| Swipe | both | shared | yes | 848 | 0 | 36 | 812 | 7.88 % [6.2 %–9.9 %] (64/812) | 2.09 % [1.3 %–3.3 %] (17/812) | 0.00 % [0.0 %–0.5 %] (0/812) | 7.88 % [6.2 %–9.9 %] (64/812) | 2.09 % [1.3 %–3.3 %] (17/812) | 9.85 % [8.0 %–12.1 %] (80/812) | 0.1 / 0.2 |
| Swipe | v1 | only | yes | 5152 | 0 | 230 | 4922 | 6.85 % [6.2 %–7.6 %] (337/4922) | 2.13 % [1.8 %–2.6 %] (105/4922) | 0.00 % [0.0 %–0.1 %] (0/4922) | 6.85 % [6.2 %–7.6 %] (337/4922) | 2.13 % [1.8 %–2.6 %] (105/4922) | 8.96 % [8.2 %–9.8 %] (441/4922) | 0.1 / 0.2 |
| Swipe | v2-b3 | only | no (counterfactual) | 5152 | 0 | 92 | 5060 | 3.74 % [3.2 %–4.3 %] (189/5060) | 0.00 % [0.0 %–0.1 %] (0/5060) | 0.00 % [0.0 %–0.1 %] (0/5060) | 0.00 % [0.0 %–0.1 %] (0/5060) | 0.00 % [0.0 %–0.1 %] (0/5060) | 3.74 % [3.2 %–4.3 %] (189/5060) | 0.1 / 0.2 |
| ForYou | v1 | all | yes | 4800 | 0 | 248 | 4552 | 6.70 % [6.0 %–7.5 %] (305/4552) | 2.09 % [1.7 %–2.5 %] (95/4552) | 0.00 % [0.0 %–0.1 %] (0/4552) | 0.00 % [0.0 %–0.1 %] (0/4552) | 0.00 % [0.0 %–0.1 %] (0/4552) | 8.74 % [8.0 %–9.6 %] (398/4552) | 0.1 / 0.2 |
| ForYou | v1 | paired-moments | yes | 4800 | 0 | 248 | 4552 | 6.70 % [6.0 %–7.5 %] (305/4552) | 2.09 % [1.7 %–2.5 %] (95/4552) | 0.00 % [0.0 %–0.1 %] (0/4552) | 0.00 % [0.0 %–0.1 %] (0/4552) | 0.00 % [0.0 %–0.1 %] (0/4552) | 8.74 % [8.0 %–9.6 %] (398/4552) | 0.1 / 0.2 |
| ForYou | v2-b3 | paired-moments | no (counterfactual) | 4800 | 0 | 191 | 4609 | 4.01 % [3.5 %–4.6 %] (185/4609) | 0.56 % [0.4 %–0.8 %] (26/4609) | 0.00 % [0.0 %–0.1 %] (0/4609) | 0.00 % [0.0 %–0.1 %] (0/4609) | 0.00 % [0.0 %–0.1 %] (0/4609) | 4.56 % [4.0 %–5.2 %] (210/4609) | 0.1 / 0.2 |
| ForYou | both | shared | yes | 1694 | 0 | 91 | 1603 | 6.43 % [5.3 %–7.7 %] (103/1603) | 1.62 % [1.1 %–2.4 %] (26/1603) | 0.00 % [0.0 %–0.2 %] (0/1603) | 0.00 % [0.0 %–0.2 %] (0/1603) | 0.00 % [0.0 %–0.2 %] (0/1603) | 7.99 % [6.8 %–9.4 %] (128/1603) | 0.1 / 0.2 |
| ForYou | v1 | only | yes | 3106 | 0 | 157 | 2949 | 6.85 % [6.0 %–7.8 %] (202/2949) | 2.34 % [1.9 %–3.0 %] (69/2949) | 0.00 % [0.0 %–0.1 %] (0/2949) | 0.00 % [0.0 %–0.1 %] (0/2949) | 0.00 % [0.0 %–0.1 %] (0/2949) | 9.16 % [8.2 %–10.3 %] (270/2949) | 0.1 / 0.2 |
| ForYou | v2-b3 | only | no (counterfactual) | 3106 | 0 | 100 | 3006 | 2.73 % [2.2 %–3.4 %] (82/3006) | 0.00 % [0.0 %–0.1 %] (0/3006) | 0.00 % [0.0 %–0.1 %] (0/3006) | 0.00 % [0.0 %–0.1 %] (0/3006) | 0.00 % [0.0 %–0.1 %] (0/3006) | 2.73 % [2.2 %–3.4 %] (82/3006) | 0.1 / 0.2 |

### Window 0.1 h (as of 2026-09-30 09:28 UTC) — 1000 served moment(s), 1000 shadow moment(s), 1000 paired

| Surface | Engine | Subset | Exposed? | Listed | Immature | Prior state | Eligible | Like / item | Dislike / item | Watchlist / item | Swipe like | Swipe dislike | Any outcome | Hours to first (p50 / p95) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All | v1 | all | yes | 15800 | 0 | 739 | 15061 | 3.78 % [3.5 %–4.1 %] (570/15061) | 1.12 % [1.0 %–1.3 %] (169/15061) | 0.00 % [0.0 %–0.0 %] (0/15061) | 1.39 % [1.2 %–1.6 %] (209/15061) | 0.42 % [0.3 %–0.5 %] (64/15061) | 4.89 % [4.6 %–5.2 %] (736/15061) | 0.1 / 0.1 |
| All | v1 | paired-moments | yes | 15800 | 0 | 739 | 15061 | 3.78 % [3.5 %–4.1 %] (570/15061) | 1.12 % [1.0 %–1.3 %] (169/15061) | 0.00 % [0.0 %–0.0 %] (0/15061) | 1.39 % [1.2 %–1.6 %] (209/15061) | 0.42 % [0.3 %–0.5 %] (64/15061) | 4.89 % [4.6 %–5.2 %] (736/15061) | 0.1 / 0.1 |
| All | v2-b3 | paired-moments | no (counterfactual) | 15800 | 0 | 447 | 15353 | 2.26 % [2.0 %–2.5 %] (347/15353) | 0.23 % [0.2 %–0.3 %] (36/15353) | 0.00 % [0.0 %–0.0 %] (0/15353) | 0.24 % [0.2 %–0.3 %] (37/15353) | 0.07 % [0.0 %–0.1 %] (10/15353) | 2.49 % [2.3 %–2.7 %] (382/15353) | 0.1 / 0.1 |
| All | both | shared | yes | 3811 | 0 | 177 | 3634 | 4.05 % [3.5 %–4.7 %] (147/3634) | 0.99 % [0.7 %–1.4 %] (36/3634) | 0.00 % [0.0 %–0.1 %] (0/3634) | 1.02 % [0.7 %–1.4 %] (37/3634) | 0.28 % [0.1 %–0.5 %] (10/3634) | 5.01 % [4.3 %–5.8 %] (182/3634) | 0.1 / 0.1 |
| All | v1 | only | yes | 11989 | 0 | 562 | 11427 | 3.70 % [3.4 %–4.1 %] (423/11427) | 1.16 % [1.0 %–1.4 %] (133/11427) | 0.00 % [0.0 %–0.0 %] (0/11427) | 1.51 % [1.3 %–1.7 %] (172/11427) | 0.47 % [0.4 %–0.6 %] (54/11427) | 4.85 % [4.5 %–5.3 %] (554/11427) | 0.1 / 0.1 |
| All | v2-b3 | only | no (counterfactual) | 11989 | 0 | 270 | 11719 | 1.71 % [1.5 %–2.0 %] (200/11719) | 0.00 % [0.0 %–0.0 %] (0/11719) | 0.00 % [0.0 %–0.0 %] (0/11719) | 0.00 % [0.0 %–0.0 %] (0/11719) | 0.00 % [0.0 %–0.0 %] (0/11719) | 1.71 % [1.5 %–2.0 %] (200/11719) | 0.1 / 0.1 |
| Home | v1 | all | yes | 5000 | 0 | 225 | 4775 | 4.06 % [3.5 %–4.7 %] (194/4775) | 1.26 % [1.0 %–1.6 %] (60/4775) | 0.00 % [0.0 %–0.1 %] (0/4775) | 0.00 % [0.0 %–0.1 %] (0/4775) | 0.00 % [0.0 %–0.1 %] (0/4775) | 5.28 % [4.7 %–5.9 %] (252/4775) | 0.1 / 0.1 |
| Home | v1 | paired-moments | yes | 5000 | 0 | 225 | 4775 | 4.06 % [3.5 %–4.7 %] (194/4775) | 1.26 % [1.0 %–1.6 %] (60/4775) | 0.00 % [0.0 %–0.1 %] (0/4775) | 0.00 % [0.0 %–0.1 %] (0/4775) | 0.00 % [0.0 %–0.1 %] (0/4775) | 5.28 % [4.7 %–5.9 %] (252/4775) | 0.1 / 0.1 |
| Home | v2-b3 | paired-moments | no (counterfactual) | 5000 | 0 | 128 | 4872 | 2.57 % [2.2 %–3.0 %] (125/4872) | 0.25 % [0.1 %–0.4 %] (12/4872) | 0.00 % [0.0 %–0.1 %] (0/4872) | 0.00 % [0.0 %–0.1 %] (0/4872) | 0.00 % [0.0 %–0.1 %] (0/4872) | 2.81 % [2.4 %–3.3 %] (137/4872) | 0.1 / 0.1 |
| Home | both | shared | yes | 1269 | 0 | 50 | 1219 | 4.27 % [3.3 %–5.6 %] (52/1219) | 0.98 % [0.6 %–1.7 %] (12/1219) | 0.00 % [0.0 %–0.3 %] (0/1219) | 0.00 % [0.0 %–0.3 %] (0/1219) | 0.00 % [0.0 %–0.3 %] (0/1219) | 5.25 % [4.1 %–6.6 %] (64/1219) | 0.1 / 0.1 |
| Home | v1 | only | yes | 3731 | 0 | 175 | 3556 | 3.99 % [3.4 %–4.7 %] (142/3556) | 1.35 % [1.0 %–1.8 %] (48/3556) | 0.00 % [0.0 %–0.1 %] (0/3556) | 0.00 % [0.0 %–0.1 %] (0/3556) | 0.00 % [0.0 %–0.1 %] (0/3556) | 5.29 % [4.6 %–6.1 %] (188/3556) | 0.1 / 0.1 |
| Home | v2-b3 | only | no (counterfactual) | 3731 | 0 | 78 | 3653 | 2.00 % [1.6 %–2.5 %] (73/3653) | 0.00 % [0.0 %–0.1 %] (0/3653) | 0.00 % [0.0 %–0.1 %] (0/3653) | 0.00 % [0.0 %–0.1 %] (0/3653) | 0.00 % [0.0 %–0.1 %] (0/3653) | 2.00 % [1.6 %–2.5 %] (73/3653) | 0.1 / 0.1 |
| Swipe | v1 | all | yes | 6000 | 0 | 266 | 5734 | 3.64 % [3.2 %–4.2 %] (209/5734) | 1.12 % [0.9 %–1.4 %] (64/5734) | 0.00 % [0.0 %–0.1 %] (0/5734) | 3.64 % [3.2 %–4.2 %] (209/5734) | 1.12 % [0.9 %–1.4 %] (64/5734) | 4.74 % [4.2 %–5.3 %] (272/5734) | 0.1 / 0.1 |
| Swipe | v1 | paired-moments | yes | 6000 | 0 | 266 | 5734 | 3.64 % [3.2 %–4.2 %] (209/5734) | 1.12 % [0.9 %–1.4 %] (64/5734) | 0.00 % [0.0 %–0.1 %] (0/5734) | 3.64 % [3.2 %–4.2 %] (209/5734) | 1.12 % [0.9 %–1.4 %] (64/5734) | 4.74 % [4.2 %–5.3 %] (272/5734) | 0.1 / 0.1 |
| Swipe | v2-b3 | paired-moments | no (counterfactual) | 6000 | 0 | 128 | 5872 | 1.98 % [1.6 %–2.4 %] (116/5872) | 0.17 % [0.1 %–0.3 %] (10/5872) | 0.00 % [0.0 %–0.1 %] (0/5872) | 0.63 % [0.5 %–0.9 %] (37/5872) | 0.17 % [0.1 %–0.3 %] (10/5872) | 2.13 % [1.8 %–2.5 %] (125/5872) | 0.1 / 0.1 |
| Swipe | both | shared | yes | 848 | 0 | 36 | 812 | 4.56 % [3.3 %–6.2 %] (37/812) | 1.23 % [0.7 %–2.3 %] (10/812) | 0.00 % [0.0 %–0.5 %] (0/812) | 4.56 % [3.3 %–6.2 %] (37/812) | 1.23 % [0.7 %–2.3 %] (10/812) | 5.67 % [4.3 %–7.5 %] (46/812) | 0.1 / 0.1 |
| Swipe | v1 | only | yes | 5152 | 0 | 230 | 4922 | 3.49 % [3.0 %–4.0 %] (172/4922) | 1.10 % [0.8 %–1.4 %] (54/4922) | 0.00 % [0.0 %–0.1 %] (0/4922) | 3.49 % [3.0 %–4.0 %] (172/4922) | 1.10 % [0.8 %–1.4 %] (54/4922) | 4.59 % [4.0 %–5.2 %] (226/4922) | 0.1 / 0.1 |
| Swipe | v2-b3 | only | no (counterfactual) | 5152 | 0 | 92 | 5060 | 1.56 % [1.3 %–1.9 %] (79/5060) | 0.00 % [0.0 %–0.1 %] (0/5060) | 0.00 % [0.0 %–0.1 %] (0/5060) | 0.00 % [0.0 %–0.1 %] (0/5060) | 0.00 % [0.0 %–0.1 %] (0/5060) | 1.56 % [1.3 %–1.9 %] (79/5060) | 0.0 / 0.1 |
| ForYou | v1 | all | yes | 4800 | 0 | 248 | 4552 | 3.67 % [3.2 %–4.3 %] (167/4552) | 0.99 % [0.7 %–1.3 %] (45/4552) | 0.00 % [0.0 %–0.1 %] (0/4552) | 0.00 % [0.0 %–0.1 %] (0/4552) | 0.00 % [0.0 %–0.1 %] (0/4552) | 4.66 % [4.1 %–5.3 %] (212/4552) | 0.0 / 0.1 |
| ForYou | v1 | paired-moments | yes | 4800 | 0 | 248 | 4552 | 3.67 % [3.2 %–4.3 %] (167/4552) | 0.99 % [0.7 %–1.3 %] (45/4552) | 0.00 % [0.0 %–0.1 %] (0/4552) | 0.00 % [0.0 %–0.1 %] (0/4552) | 0.00 % [0.0 %–0.1 %] (0/4552) | 4.66 % [4.1 %–5.3 %] (212/4552) | 0.0 / 0.1 |
| ForYou | v2-b3 | paired-moments | no (counterfactual) | 4800 | 0 | 191 | 4609 | 2.30 % [1.9 %–2.8 %] (106/4609) | 0.30 % [0.2 %–0.5 %] (14/4609) | 0.00 % [0.0 %–0.1 %] (0/4609) | 0.00 % [0.0 %–0.1 %] (0/4609) | 0.00 % [0.0 %–0.1 %] (0/4609) | 2.60 % [2.2 %–3.1 %] (120/4609) | 0.1 / 0.1 |
| ForYou | both | shared | yes | 1694 | 0 | 91 | 1603 | 3.62 % [2.8 %–4.6 %] (58/1603) | 0.87 % [0.5 %–1.5 %] (14/1603) | 0.00 % [0.0 %–0.2 %] (0/1603) | 0.00 % [0.0 %–0.2 %] (0/1603) | 0.00 % [0.0 %–0.2 %] (0/1603) | 4.49 % [3.6 %–5.6 %] (72/1603) | 0.1 / 0.1 |
| ForYou | v1 | only | yes | 3106 | 0 | 157 | 2949 | 3.70 % [3.1 %–4.4 %] (109/2949) | 1.05 % [0.7 %–1.5 %] (31/2949) | 0.00 % [0.0 %–0.1 %] (0/2949) | 0.00 % [0.0 %–0.1 %] (0/2949) | 0.00 % [0.0 %–0.1 %] (0/2949) | 4.75 % [4.0 %–5.6 %] (140/2949) | 0.0 / 0.1 |
| ForYou | v2-b3 | only | no (counterfactual) | 3106 | 0 | 100 | 3006 | 1.60 % [1.2 %–2.1 %] (48/3006) | 0.00 % [0.0 %–0.1 %] (0/3006) | 0.00 % [0.0 %–0.1 %] (0/3006) | 0.00 % [0.0 %–0.1 %] (0/3006) | 0.00 % [0.0 %–0.1 %] (0/3006) | 1.60 % [1.2 %–2.1 %] (48/3006) | 0.1 / 0.1 |

## 4. Data-quality guardrails

Traffic left out of user-linked figures: 0 test account(s) (e-mail suffix rule, nothing printed), 0 request-rate outlier(s). Groups too small to show a rate: 2 of 42.

| Check | Value | Limit | Status | Note |
|---|---|---|---|---|
| Duplicate impressions (same user, title, surface, moment) | 0.00 % (0/15800) | ≤ 0.5 % | Pass | a retry or double write would inflate counts |
| Impression lists dropped (queue full) | 0.00 % (0/1000) | ≤ 1.0 % | Pass | dropped lists are missing impressions |
| Shadow requests dropped (queue full) | 0.00 % (0/1000) | ≤ 1.0 % | Pass | sampled requests that got no comparison |
| Shadow jobs stale (older than MaxJobAge) | 0.00 % (0/1000) | ≤ 2.0 % | Pass | the backlog was too long for the comparison to be meaningful |
| Shadow requests without a snapshot | 0.00 % (0/1000) | ≤ 5.0 % | Pass | expected only right after startup or a first build |
| Shadow jobs failed | 0.00 % (0/1000) | ≤ 1.0 % | Pass | errors while computing or storing a comparison |
| Observer failures (counted) | n/a (n=0) | ≤ 0.0 % | Pass | the measurement hook must never fail |
| Served items already evaluated before the moment (interaction-before-impression) | 4.68 % (739/15800) | – | Info | excluded from outcome rates; Home hides most of them by rule, Discover "Sana özel" does not |

## 5. Operational metrics

### From the stored health samples

23 sample(s) covering 0.0 h.

| Metric | Value |
|---|---|
| Shadow drop rate (queue full) | 0.00 % [0.0 %–0.4 %] (0/1000) |
| Shadow sampled requests without snapshot | 0.00 % [0.0 %–0.4 %] (0/1000) |
| Shadow stale jobs | 0.00 % [0.0 %–0.4 %] (0/1000) |
| Shadow job failures | 0.00 % [0.0 %–0.4 %] (0/1000) |
| Shadow jobs completed | 100.00 % [99.6 %–100.0 %] (1000/1000) |
| Impression lists dropped | 0.00 % [0.0 %–0.4 %] (0/1000) |
| Impression write failures | 0.00 % [0.0 %–0.4 %] (0/1000) |
| Observer failures | 0 |
| Deepest queues (shadow / impressions) | 9 / 20 |
| Managed heap MB (min / p50 / p95) | 53 / 62 |
| Snapshot titles / rebuilds / failed rebuilds | 11880 / 0 / 0 |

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

Served (V1) impressions in the period: 15800 items in 1000 list(s) from 1000 user(s) — 1000.0 lists/day.

| Evidence bucket | Share of served lists | Comparisons/day at 1 % | at 5 % | at 25 % | at 100 % | Days to 300 comparisons at 5 % |
|---|---|---|---|---|---|---|
| 0 | 0 % | 0.0 | 0.1 | 0.2 | 1.0 | 6000 |
| 1–9 | 19 % | 1.9 | 9.5 | 47.5 | 190.0 | 32 |
| 10–49 | 34 % | 3.4 | 17.1 | 85.2 | 341.0 | 18 |
| 50+ | 47 % | 4.7 | 23.4 | 117.0 | 468.0 | 13 |

Projection assumes today's traffic and evidence mix stay the same; with no traffic the days are undefined.

### Match-calibration dataset (collect only — nothing is fitted, no percentage is produced)

Rows (one per served item): 15800, from 1000 pseudonymous user key(s); usable (window over, no prior state): 15061; usable in V2's *confident* state: 11881 with 825 later likes. Fitting bar (mirrors `MatchCalibrationTable.Assess`): ≥ 10000 confident rows and ≥ 250 positives → **enough to consider fitting** (100 % of rows, 100 % of positives).

## 7. Go / no-go for a limited V2 rollout

**Verdict: NOT ENOUGH DATA — keep the shadow sample running**

| Group | Criterion | Requirement | Measured | Status |
|---|---|---|---|---|
| Safety | Shadow job failure rate | ≤ 1 % (n ≥ 30) | 0.00 % (0/1000) | Pass |
| Safety | Shadow drop rate (queue full) | ≤ 1 % (n ≥ 30) | 0.00 % (0/1000) | Pass |
| Safety | Stale shadow jobs | ≤ 2 % (n ≥ 30) | 0.00 % (0/1000) | Pass |
| Safety | Sampled requests without a snapshot | ≤ 5 % (n ≥ 30) | 0.00 % (0/1000) | Pass |
| Safety | Impression lists dropped | ≤ 1 % (n ≥ 30) | 0.00 % (0/1000) | Pass |
| Safety | Impression write failures | ≤ 1 % (n ≥ 30) | 0.00 % (0/1000) | Pass |
| Safety | Observer failures | = 0 | 0 | Pass |
| Safety | Shadow queue depth | peak ≤ 50 % of 256 | peak 9 | Pass |
| Safety | V2 shadow latency (incl. loading the user's state) | p95 < 150 ms | p95 6 ms (n=1000) | Pass |
| Safety | Request latency with shadow on vs off (paced load test, worst-case 100 % sampling) | p50 ≤ +2 ms; p95 ≤ +120 ms (twice the noise, at least 10) and noise sd ≤ 25 ms to be resolvable | p50 -3.4 ms, p95 -26.3 ms, noise sd 60 ms — too noisy to resolve p95 | InsufficientData |
| Safety | V2 snapshot memory | ≤ 100 MB | 27 MB | Pass |
| Data | Comparisons with evidence 1–9 | ≥ 300 | 206 | InsufficientData |
| Data | Comparisons with evidence 10–49 | ≥ 300 | 330 | Pass |
| Data | Comparisons with evidence 50+ | ≥ 300 | 463 | Pass |
| Data | Days of health coverage | ≥ 14 days | 0.0 days | InsufficientData |
| Data | Mature eligible V2-only suggestions with later likes | ≥ 2000 items and ≥ 50 likes | 11719 items, 407 likes | Pass |
| Behaviour | Cold start: V2 shows no personal match | ≥ 99 % of cold-start titles unlabelled | n=1 | InsufficientData |
| Context (not a gate) | Later-like rate: V2-only suggestions (never shown) vs V1-only titles (shown) | context only | V2-only 3.47 % (n=11719) vs V1-only 7.12 % (n=11427) | Info |
| Context (not a gate) | Under saturation (closed-loop burst, all workers busy) with shadow 5 % | context only | request p50 +7.6 ms (+10%), 0 % of shadow jobs dropped by the full queue | Info |
| Context (not a gate) | Under saturation (closed-loop burst, all workers busy) with shadow 100 % | context only | request p50 +21.5 ms (+28%), 69 % of shadow jobs dropped by the full queue | Info |

The counterfactual comparison is context only. "Go" here means "safe and measurable enough to design a controlled exposure test", never "V2 is better": only exposing V2 to real users, with a proper experiment, can show that.
