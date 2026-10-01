using CineMatch.Application.Recommendations;
using CineMatch.Application.Recommendations.Analytics;
using CineMatch.Infrastructure.Persistence;
using CineMatch.Infrastructure.Recommendations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CineMatch.Evaluation.Data;
using CineMatch.Evaluation.Evaluation;
using CineMatch.Evaluation.Latency;
using CineMatch.Evaluation.Personas;
using CineMatch.Evaluation.Recommenders;
using CineMatch.Evaluation.Reporting;
using CineMatch.Application.Recommendations.V2;

// Offline recommendation benchmark. Usage (from apps/api):
//   dotnet run -c Release --project tests/CineMatch.Evaluation -- synthetic
//   dotnet run -c Release --project tests/CineMatch.Evaluation -- levels
//   dotnet run -c Release --project tests/CineMatch.Evaluation -- personas [--write-baseline]
//   dotnet run -c Release --project tests/CineMatch.Evaluation -- db --conn "<disposable copy>" --name real-copy
//   dotnet run -c Release --project tests/CineMatch.Evaluation -- latency --conn "<12K perf database>"
//   dotnet run -c Release --project tests/CineMatch.Evaluation -- compare
//   dotnet run -c Release --project tests/CineMatch.Evaluation -- report
// V2 generations B1/B2/B3 (Phases 13B.1–13B.3, shadow engine; V1 baselines are never rewritten by these):
//   v3 | v3-levels | v3-personas | v3-db --conn <cs> --name <n> | v3-latency --conn <cs> | v3-analysis | v3-report
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var json = new JsonSerializerOptions
{
    WriteIndented = true,
    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    Converters = { new JsonStringEnumConverter() },
};
var outDir = Arg("--out") ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "baselines"));
Directory.CreateDirectory(outDir);
// Phase 13C: the production Home rule changed (liked/favorite/rated titles are no longer recommended). The 13A baseline commands
// keep reproducing the frozen baseline with the legacy rule; the V2 commands default to the current rule and write v4-* files
// (--home-exclusion legacy reproduces the archived v3-* run).
var homeExclusion = string.Equals(Arg("--home-exclusion"), "legacy", StringComparison.OrdinalIgnoreCase) ? HomeExclusionMode.Legacy : HomeExclusionMode.Current;
var prefix = Arg("--prefix") ?? (homeExclusion == HomeExclusionMode.Legacy ? "v3" : "v4");
var frozenV1 = new V1Recommender(HomeExclusionMode.Legacy);
IRecommender[] engines = [frozenV1, new PopularityRecommender()];
var command = args.FirstOrDefault() ?? "help";

switch (command)
{
    case "synthetic":
    {
        var data = SyntheticDataset.Build();
        Save("v1-synthetic.json", Evaluate(data));
        break;
    }
    case "db":
    {
        var name = Arg("--name") ?? "db";
        var data = await DbDatasetLoader.LoadAsync(Required("--conn"), name);
        Console.WriteLine($"{name}: {data.Catalog.Count} titles, {data.Users.Count} users with interactions");
        Save($"v1-{name}.json", Evaluate(data));
        break;
    }
    case "levels":
    {
        var results = LevelsExperiment.Run(frozenV1, SyntheticDataset.Build());
        foreach (var r in results) Console.WriteLine(r);
        Save("v1-levels.json", results);
        break;
    }
    case "personas":
    {
        var checks = PersonaSuite.Run(frozenV1);
        foreach (var c in checks) Console.WriteLine($"{(c.Passed ? "PASS" : "FAIL")}  {c.Persona,-20} {c.Check,-22} {c.Detail}");
        if (args.Contains("--write-baseline")) Save("persona-baseline.v1.json", checks);
        break;
    }
    case "latency":
    {
        var results = await LatencyBenchmark.RunAsync(Required("--conn"));
        foreach (var r in results) Console.WriteLine(r);
        Save("v1-latency.json", results);
        break;
    }
    case "compare" when Arg("--conn") is { } conn:
    {
        var name = Arg("--name") ?? "db";
        var data = await DbDatasetLoader.LoadAsync(conn, name);
        var comparison = Comparison.Compare(frozenV1, new PopularityRecommender(), data, Surface.Home);
        Console.WriteLine(comparison);
        Save($"v1-significance-{name}.json", comparison);
        break;
    }
    case "compare":
    {
        var data = SyntheticDataset.Build();
        var splits = OfflineEvaluator.Splits(data);
        var comparison = Comparison.Compare(frozenV1, new PopularityRecommender(), data, Surface.Home, splits);
        var calibration = Comparison.Calibration(frozenV1, data, splits: splits);
        Console.WriteLine(comparison);
        foreach (var b in calibration) Console.WriteLine(b);
        Save("v1-significance.json", new { V1VsPopularity = comparison, MatchCalibration = calibration });
        break;
    }
    case "v3":
    {
        var data = SyntheticDataset.Build();
        var splits = OfflineEvaluator.Splits(data);
        var v1 = new V1Recommender(homeExclusion);
        var popularity = new PopularityRecommender();
        var generations = V2Recommender.Generations(homeExclusion);
        var (b1, b2, b3) = (generations[0], generations[1], generations[2]);
        var ablations = V2Recommender.Ablations(homeExclusion);
        var rows = new List<EvaluationResult>();
        foreach (var (engine, surfaces) in new (IRecommender, Surface[])[] { (v1, [Surface.Home, Surface.Swipe, Surface.ForYou]), (popularity, [Surface.Home]) }
            .Concat(generations.Concat(ablations).Select(v => ((IRecommender)v, new[] { Surface.Home, Surface.Swipe, Surface.ForYou }))))
            foreach (var surface in surfaces) rows.Add(Print(OfflineEvaluator.Evaluate(engine, data, surface, splits)));

        var comparisons = new List<ComparisonResult>
        {
            Comparison.Compare(b3, v1, data, Surface.Home, splits),
            Comparison.Compare(b3, popularity, data, Surface.Home, splits),
            Comparison.Compare(b3, b1, data, Surface.Home, splits),
            Comparison.Compare(b3, b2, data, Surface.Home, splits),
            Comparison.Compare(b1, v1, data, Surface.Home, splits),
            Comparison.Compare(b1, popularity, data, Surface.Home, splits),
            Comparison.Compare(b2, v1, data, Surface.Home, splits),
            Comparison.Compare(b2, popularity, data, Surface.Home, splits),
            Comparison.Compare(b3, v1, data, Surface.Swipe, splits),
            Comparison.Compare(b3, v1, data, Surface.ForYou, splits),
        };
        comparisons.AddRange(ablations.Select(a => Comparison.Compare(a, b3, data, Surface.Home, splits)));
        foreach (var c in comparisons) Console.WriteLine(c);
        var calibration = new Dictionary<string, IReadOnlyList<CalibrationBucket>>();
        foreach (var engine in new IRecommender[] { v1, b1, b2, b3 }) calibration[engine.Name] = Comparison.Calibration(engine, data, splits: splits);
        foreach (var (engine, buckets) in calibration) foreach (var b in buckets) Console.WriteLine($"{engine} {b}");

        // Candidate sources behind B3's Home top 10, and the generated pool size.
        var sources = new Dictionary<string, double>();
        var poolSizes = new List<double>();
        var items = 0;
        foreach (var s in splits)
        {
            poolSizes.Add(b3.Candidates(data, s.History, s.Now).Count);
            foreach (var r in b3.RecommendDetailed(data, s.History, Surface.Home, 10, s.Now))
            {
                items++;
                foreach (var flag in Enum.GetValues<CandidateSource>().Where(f => f != CandidateSource.None && r.Sources.HasFlag(f)))
                    sources[flag.ToString()] = sources.GetValueOrDefault(flag.ToString()) + 1;
                var personalOnly = (r.Sources & (CandidateSource.Popular | CandidateSource.Quality | CandidateSource.Trend)) == 0;
                if (personalOnly) sources["(personal/exploration only)"] = sources.GetValueOrDefault("(personal/exploration only)") + 1;
                if (r.Exploration) sources["(exploration slot)"] = sources.GetValueOrDefault("(exploration slot)") + 1;
            }
        }
        var breakdown = sources.ToDictionary(kv => kv.Key, kv => kv.Value / items);
        foreach (var (k, v) in breakdown.OrderByDescending(kv => kv.Value)) Console.WriteLine($"source {k,-28} {v:P1}");
        var pool = Distribution.Of(poolSizes);
        Console.WriteLine($"candidate pool {pool}");
        Save($"{prefix}-synthetic.json", new V3Synthetic(rows, comparisons, calibration, breakdown, pool));
        break;
    }
    case "v3-levels":
    {
        var data = SyntheticDataset.Build();
        var levels = new Dictionary<string, IReadOnlyList<LevelResult>>();
        foreach (var engine in new IRecommender[] { new V1Recommender(homeExclusion) }.Concat(V2Recommender.Generations(homeExclusion)).Concat(V2Recommender.Ablations(homeExclusion)))
        {
            levels[engine.Name] = LevelsExperiment.Run(engine, data);
            foreach (var r in levels[engine.Name]) Console.WriteLine($"{engine.Name,-12} {r}");
        }
        Save($"{prefix}-levels.json", levels);
        break;
    }
    case "v3-personas":
    {
        var suites = new Dictionary<string, IReadOnlyList<PersonaCheck>>();
        // V1 under the selected Home rule too (the pinned 13A baseline itself stays on the legacy rule).
        suites["V1"] = PersonaSuite.Run(new V1Recommender(homeExclusion));
        Console.WriteLine($"V1: {suites["V1"].Count(c => c.Passed)}/{suites["V1"].Count}");
        foreach (var engine in V2Recommender.Generations(homeExclusion).Concat(V2Recommender.Ablations(homeExclusion)))
        {
            suites[engine.Name] = PersonaSuite.Run(engine);
            Console.WriteLine($"{engine.Name}: {suites[engine.Name].Count(c => c.Passed)}/{suites[engine.Name].Count}");
        }
        foreach (var c in suites["B3"]) Console.WriteLine($"{(c.Passed ? "PASS" : "FAIL")}  {c.Persona,-20} {c.Check,-22} {c.Detail}");
        Save($"persona-{prefix}.json", suites);
        break;
    }
    case "v3-db":
    {
        var name = Arg("--name") ?? "db";
        var data = await DbDatasetLoader.LoadAsync(Required("--conn"), name);
        Console.WriteLine($"{name}: {data.Catalog.Count} titles, {data.Users.Count} users with interactions, {data.Catalog.Count(m => m.VoteCount is not null)} with vote counts");
        var splits = OfflineEvaluator.Splits(data);
        var v1 = new V1Recommender(homeExclusion);
        var popularity = new PopularityRecommender();
        var generations = V2Recommender.Generations(homeExclusion);
        var rows = new List<EvaluationResult>();
        foreach (var (engine, surfaces) in new (IRecommender, Surface[])[] { (v1, [Surface.Home, Surface.Swipe, Surface.ForYou]), (popularity, [Surface.Home]) }
            .Concat(generations.Select(g => ((IRecommender)g, new[] { Surface.Home, Surface.Swipe, Surface.ForYou }))))
            foreach (var surface in surfaces) rows.Add(Print(OfflineEvaluator.Evaluate(engine, data, surface, splits)));
        var comparisons = new List<ComparisonResult> { Comparison.Compare(v1, popularity, data, Surface.Home, splits) };
        foreach (var g in generations)
        {
            comparisons.Add(Comparison.Compare(g, v1, data, Surface.Home, splits));
            comparisons.Add(Comparison.Compare(g, popularity, data, Surface.Home, splits));
        }
        foreach (var c in comparisons) Console.WriteLine(c);
        Save($"{prefix}-{name}.json", new V2Db(rows, comparisons));
        break;
    }
    case "v3-latency":
    {
        var (results, statsMs) = await V2LatencyBenchmark.RunAsync(Required("--conn"));
        foreach (var r in results) Console.WriteLine(r);
        Console.WriteLine($"catalog stats snapshot: {statsMs} ms");
        Save($"{prefix}-latency.json", new V2Latency(results, statsMs));
        break;
    }
    case "v3-analysis":
    {
        var data = SyntheticDataset.Build();
        var splits = OfflineEvaluator.Splits(data);
        var v1 = new V1Recommender(homeExclusion);
        var generations = V2Recommender.Generations(homeExclusion);
        var (b1, b3) = (generations[0], generations[2]);
        IRecommender[] four = [v1, generations[0], generations[1], generations[2]];

        var shares = Attribution.ExistingInteractions(data, splits, four);
        foreach (var x in shares) Console.WriteLine(x);

        // What-if (measurement only): the same exclusion applied to every engine's Home list.
        Func<CineMatch.Domain.Interactions.UserMediaInteraction, bool> evaluated = st =>
            st.IsFavorite || st.Reaction is CineMatch.Domain.Interactions.Reaction.Like or CineMatch.Domain.Interactions.Reaction.Dislike || st.IsWatched;
        Func<CineMatch.Domain.Interactions.UserMediaInteraction, bool> evaluatedOrListed = st => evaluated(st) || st.InWatchlist;
        var excluding = four.Select(e => (IRecommender)new ExcludingRecommender(e, evaluated, "+evaluated"))
            .Concat(four.Select(e => (IRecommender)new ExcludingRecommender(e, evaluatedOrListed, "+evaluated+watchlist"))).ToList();
        var whatIf = excluding.Select(e => Print(OfflineEvaluator.Evaluate(e, data, Surface.Home, splits))).ToList();
        var whatIfComparisons = new List<ComparisonResult>();
        foreach (var suffix in new[] { "+evaluated", "+evaluated+watchlist" })
        {
            var byName = excluding.Where(e => e.Name.EndsWith(suffix) && e.Name.Length - suffix.Length <= 3).ToDictionary(e => e.Name[..^suffix.Length]);
            whatIfComparisons.Add(Comparison.Compare(byName["B3"], byName["V1"], data, Surface.Home, splits));
            whatIfComparisons.Add(Comparison.Compare(byName["B1"], byName["V1"], data, Surface.Home, splits));
        }
        foreach (var c in whatIfComparisons) Console.WriteLine(c);

        // Deep profiles: level protocol attribution with real engines and never-adopted diagnostic variants.
        var baseline = EngineV2Options.Phase13B1 with { HomeExclusion = homeExclusion };
        var onlyGenre = baseline with { DirectorWeight = 0, CastWeight = 0, EraWeight = 0, LanguageWeight = 0, TypeWeight = 0, RuntimeWeight = 0 };
        var diagnostics = new IRecommender[]
        {
            new V2Recommender("diag-genreOnly", onlyGenre),
            new V2Recommender("diag-directorOnly", onlyGenre with { GenreWeight = 0, DirectorWeight = 1 }),
            new V2Recommender("diag-castOnly", onlyGenre with { GenreWeight = 0, CastWeight = 1 }),
            new V2Recommender("diag-attributesOnly", onlyGenre with { GenreWeight = 0, EraWeight = 0.1, LanguageWeight = 0.1, TypeWeight = 0.075, RuntimeWeight = 0.075 }),
            new V2Recommender("diag-personal0.4", baseline with { MaxPersonalWeight = 0.4 }),
            new V2Recommender("diag-personal1.0", baseline with { MaxPersonalWeight = 1.0 }),
            new V2Recommender("diag-saturation", baseline with { UseSaturation = true }),
        };
        var levels = Attribution.LevelAttributions(data, four.Concat(diagnostics).ToList());
        foreach (var l in levels) Console.WriteLine(l);
        var auc = Attribution.SignalAucs(data, b1);
        foreach (var a in auc) Console.WriteLine($"AUC L{a.Level}: prior {a.AucPrior:F3} affinity {a.AucAffinity:F3} conf {a.MeanConfidence:F2} w {a.ActualPersonalWeight:F2} | {string.Join(" ", a.AucByPersonalWeight.Select(kv => $"{kv.Key}:{kv.Value:F3}"))}");
        var relevant = Attribution.RelevantDistributions(data, b3);
        foreach (var r in relevant) Console.WriteLine(r);
        var rankCalibration = four.ToDictionary(e => e.Name, e => Attribution.RankCalibration(e, data, splits));
        foreach (var (name, buckets) in rankCalibration) Console.WriteLine($"{name} {string.Join(" | ", buckets.Select(b => $"{b.Ranks}: {b.RelevantRate:P2}"))}");
        Save($"{prefix}-analysis.json", new AttributionReport(shares, whatIf, whatIfComparisons, levels, auc, relevant, rankCalibration));
        break;
    }
    case "v3-slots":
    {
        var data = SyntheticDataset.Build();
        var splits = OfflineEvaluator.Splits(data);
        var v1 = new V1Recommender(homeExclusion);
        var generations = V2Recommender.Generations(homeExclusion);
        var (b1, b2, b3) = (generations[0], generations[1], generations[2]);

        var classRates = Attribution.ClassHitRates(data, splits, b2).Concat(Attribution.ClassHitRates(data, splits, b3)).ToList();
        foreach (var c in classRates) Console.WriteLine($"{c.Engine} {c.Positions,-5} slot {c.Slot} {c.Lane,-4} items {c.Items,6} hit {c.HitRate:P2}");

        VariantResult Variant(V2Recommender e, string description)
        {
            var home = OfflineEvaluator.Evaluate(e, data, Surface.Home, splits);
            Console.WriteLine($"{e.Name,-26} NDCG {home.NdcgAt10:F4} R@20 {home.RecallAt20:F4} Hit {home.HitRateAt10:F3} ILD {home.IntraListDiversity:F3} cov {home.CatalogCoverage:P2} pop {home.PopularityPercentile:F1} gini {home.ExposureGini:F3} nov {home.Novelty:F2}");
            return new VariantResult(e.Name, description, home, Comparison.Compare(e, b1, data, Surface.Home, splits), Comparison.Compare(e, v1, data, Surface.Home, splits));
        }
        var d = EngineV2Options.Default with { HomeExclusion = homeExclusion };
        var sensitivity = new List<VariantResult>
        {
            Variant(new V2Recommender("B3 (default)", d), "RRRRRDRDRE, tail floor 0.75"),
            Variant(new V2Recommender("first draft", d with { SlotPattern = "RRRDRRRDRE", TailRelevanceFloor = double.NegativeInfinity }), "RRRDRRRDRE, no tail floor (first B3 run)"),
            Variant(new V2Recommender("pattern RRRDRRRDRE", d with { SlotPattern = "RRRDRRRDRE" }), "RRRDRRRDRE, tail floor 0.75"),
            Variant(new V2Recommender("pattern RRRRRRDRDE", d with { SlotPattern = "RRRRRRDRDE" }), "RRRRRRDRDE, tail floor 0.75"),
            Variant(new V2Recommender("tail floor off", d with { TailRelevanceFloor = double.NegativeInfinity }), "default pattern, no tail floor"),
            Variant(new V2Recommender("tail floor 0.5", d with { TailRelevanceFloor = 0.5 }), "default pattern, tail floor 0.5"),
            Variant(new V2Recommender("tail floor 1.0 (strict lanes)", d with { TailRelevanceFloor = 1.0 }), "default pattern, tail only through D/E"),
            Variant(new V2Recommender("no D, no E", d with { UseDiversitySlot = false, UseExplorationSlot = false }), "relevance slots only"),
        };
        // Scoring-family diagnostics on B1's pool (never adopted): is the multi-feature blend better than genre alone on the main benchmark?
        var baseline = EngineV2Options.Phase13B1 with { HomeExclusion = homeExclusion };
        var onlyGenre = baseline with { DirectorWeight = 0, CastWeight = 0, EraWeight = 0, LanguageWeight = 0, TypeWeight = 0, RuntimeWeight = 0 };
        var diagnostics = new List<VariantResult>
        {
            Variant(new V2Recommender("diag B1", baseline), "13B.1 reference"),
            Variant(new V2Recommender("diag genreOnly", onlyGenre), "genre family only"),
            Variant(new V2Recommender("diag personal0.4", baseline with { MaxPersonalWeight = 0.4 }), "lower personal weight"),
            Variant(new V2Recommender("diag personal1.0", baseline with { MaxPersonalWeight = 1.0 }), "higher personal weight"),
            Variant(new V2Recommender("diag saturation", baseline with { UseSaturation = true }), "evidence saturation on"),
        };
        var deciles = Attribution.AffinityDeciles(data, splits, b3);
        foreach (var x in deciles) Console.WriteLine($"affinity decile {x.Decile,2}: items {x.Items,6} affinity [{x.AffinityMin:F3}, {x.AffinityMax:F3}] match {x.MatchMin}–{x.MatchMax} liked {x.RelevantRate:P2}");
        Save($"{prefix}-slots.json", new SlotReport(classRates, sensitivity, diagnostics, deciles));
        break;
    }
    case "shadow-loadtest":
    {
        var conn = Required("--conn");
        RefuseProductionDatabase(conn);
        var runs = await ShadowLoadTest.RunAsync(conn, int.Parse(Arg("--rounds") ?? "3"), showcase: !args.Contains("--no-showcase"));
        Save("shadow-loadtest.json", runs);
        break;
    }
    case "shadow-validation":
    {
        var conn = Required("--conn");
        RefuseProductionDatabase(conn);
        var days = int.Parse(Arg("--days") ?? "14");
        var minSample = int.Parse(Arg("--min-sample") ?? "30");
        var windows = (Arg("--windows") ?? "24,168").Split(',').Select(h => TimeSpan.FromHours(double.Parse(h, CultureInfo.InvariantCulture))).ToList();
        var now = DateTime.UtcNow;
        var from = now.AddDays(-days);

        await using var provider = LatencyBenchmark.BuildProvider(conn);
        var data = await LatencyBenchmark.WithScope(provider, sp => RecommendationAnalyticsLoader.LoadAsync(
            sp.GetRequiredService<AppDbContext>(), from, now, args.Contains("--include-test-accounts") ? new TrafficFilter([]) : TrafficFilter.Default, windows.Max(), TimeSpan.FromDays(180), default));
        var analytics = ShadowAnalytics.Build(data.Comparisons, data.Health, minSample);
        var outcomes = windows.Select(w => OutcomeAttribution.Build(data.Served, data.Shadow, data.Interactions, w, now, minSample)).ToList();
        var pipeline = await LatencyBenchmark.WithScope(provider, sp => V2SnapshotBuilder.BuildAsync(sp.GetRequiredService<AppDbContext>(), EngineV2Options.Default, default));
        var dataset = CalibrationDatasetBuilder.Build(data.Served, data.Interactions, pipeline, windows[0], now, Arg("--salt") ?? Guid.NewGuid().ToString("N"));
        var quality = DataQuality.Build(data.Served, outcomes[0], analytics, data.ExcludedTestUsers, data.ExcludedBotUsers, minSample: minSample);

        var loadFile = Arg("--loadtest") ?? Path.Combine(outDir, "shadow-loadtest.json");
        var loadRuns = File.Exists(loadFile) ? JsonSerializer.Deserialize<List<LoadRun>>(File.ReadAllText(loadFile), json) : null;
        double? Delta(Func<LoadRun, double> f)
        {
            if (loadRuns is null) return null;
            double? Mean(string config) => loadRuns.Where(x => x.Scenario.StartsWith("paced") && x.Config == config).Select(f).DefaultIfEmpty(double.NaN).Average() is var m && !double.IsNaN(m) ? m : null;
            return Mean("shadow 100 %") - Mean("shadow off");
        }
        var snapshotMb = loadRuns?.Where(x => x.SnapshotMegabytes > 0).Select(x => x.SnapshotMegabytes).DefaultIfEmpty(double.NaN).Average();
        double? Noise() => loadRuns is null ? null : StdDev(loadRuns.Where(x => x.Scenario.StartsWith("paced") && x.Config == "shadow off").Select(x => x.P95Ms).ToList());
        var context = new List<(string, string)>();
        if (loadRuns is not null)
            foreach (var config in new[] { "shadow 5 %", "shadow 100 %" })
            {
                var off = loadRuns.Where(x => x.Scenario.StartsWith("burst") && x.Config == "shadow off").ToList();
                var on = loadRuns.Where(x => x.Scenario.StartsWith("burst") && x.Config == config).ToList();
                if (off.Count == 0 || on.Count == 0) continue;
                var dropped = on.Sum(x => x.ShadowDropped) / (double)Math.Max(1, on.Sum(x => x.ShadowQueued + x.ShadowDropped));
                context.Add(($"Under saturation (closed-loop burst, all workers busy) with {config}", $"request p50 {on.Average(x => x.P50Ms) - off.Average(x => x.P50Ms):+0.0;-0.0} ms ({on.Average(x => x.P50Ms) / off.Average(x => x.P50Ms) - 1:+0%;-0%}), {dropped:P0} of shadow jobs dropped by the full queue"));
            }
        var assessment = RolloutCriteria.Evaluate(analytics, outcomes[0], new RolloutInputs(256, snapshotMb is { } mb && !double.IsNaN(mb) ? mb : null, Delta(x => x.P50Ms), Delta(x => x.P95Ms), Noise(), context));

        var reportName = Arg("--report") ?? "SHADOW_VALIDATION_REPORT.md";
        var source = new NpgsqlConnectionStringBuilder(conn).Database ?? "?";
        File.WriteAllText(Path.Combine(outDir, reportName), ShadowValidationReport.Build(new ValidationInputs(source!, from, now, minSample, data.Served, analytics, outcomes, quality, dataset, assessment, loadRuns, snapshotMb, Arg("--note"))));
        Save(Path.ChangeExtension(reportName, ".json").ToLowerInvariant().Replace('_', '-'), new { analytics, outcomes, quality, assessment, sufficiency = dataset.Sufficiency });
        if (Arg("--dataset") is { } datasetPath)
        {
            File.WriteAllLines(datasetPath, dataset.Rows.Select(row => JsonSerializer.Serialize(row, new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals, Converters = { new JsonStringEnumConverter() } })));
            Console.WriteLine($"wrote {dataset.Rows.Count} calibration rows to {datasetPath}");
        }
        Console.WriteLine($"verdict: {assessment.Verdict}; {analytics.Requests} comparison(s), {data.Served.Count} served item(s), {data.Shadow.Count} shadow item(s), {dataset.Sufficiency.Usable} usable calibration row(s)");
        break;
    }
    case "snapshot-lifecycle":
    {
        var results = await SnapshotLifecycleBenchmark.RunAsync(Required("--conn"));
        Console.WriteLine(results);
        Save($"{prefix}-snapshot-lifecycle.json", results);
        break;
    }
    case "match-calibration":
    {
        var report = MatchCalibrationExperiment.Run(SyntheticDataset.Build(), V2Recommender.Generations(homeExclusion)[2]);
        File.WriteAllText(Path.Combine(outDir, "MATCH_CALIBRATION_REPORT.md"), MatchCalibrationExperiment.Markdown(report));
        Save("match-calibration.json", report);
        Console.WriteLine($"hold-out {report.HoldoutItems} items; readiness: {(report.Assessment.ProductionReady ? "READY" : "NOT READY")}");
        foreach (var b in report.NewCurve) Console.WriteLine($"  new {b.Band}: {b.Items} items, {b.Positives} liked, {b.Rate:P2}");
        break;
    }
    case "v3-director":
    {
        // Diagnostic for the director-fan persona (no engine tuning, no benchmark change): which of the director's titles
        // does the persona's expectation count, and where do the other films of the same director land?
        var catalog = SyntheticDataset.BuildCatalog();
        var data = new EvalDataset("persona-catalog", catalog.Media, []);
        var director = data.ByPopularity.Take(1_500).SelectMany(m => m.Directors.Select(d => (d, m))).GroupBy(x => x.d)
            .Select(g => (Id: g.Key, Titles: g.Select(x => x.m).OrderByDescending(m => m.Popularity).ToList()))
            .Where(g => g.Titles.Select(m => m.Genres[0]).Distinct().Count() >= 2)
            .OrderByDescending(g => g.Titles.Count).ThenBy(g => g.Id).First();
        var liked = director.Titles.Take(4).Select(m => m.Id).ToHashSet();
        var heldOut = director.Titles.Skip(4).Select(m => m.Id).ToHashSet();
        var all = data.Catalog.Where(m => m.Directors.Contains(director.Id)).OrderBy(m => data.PopularityRank[m.Id]).ToList();
        Console.WriteLine($"director has {all.Count} titles in the catalog; the persona counts {heldOut.Count} held-out ones (top-1,500 by popularity)");
        foreach (var m in all)
            Console.WriteLine($"  popularity rank {data.PopularityRank[m.Id],5}  rating {m.Rating}  {(liked.Contains(m.Id) ? "LIKED" : heldOut.Contains(m.Id) ? "held-out (counted)" : "not counted by the persona")}  {string.Join("/", m.Genres)}");
        var history = director.Titles.Take(4).Select((m, i) => new EvalEvent(m.Id, EvalAction.Like, SyntheticDataset.Epoch.AddHours(i))).ToList();
        var now = history[^1].AtUtc.AddMinutes(1);
        foreach (var engine in V2Recommender.Generations(homeExclusion))
        {
            var top = engine.RecommendDetailed(data, history, Surface.Home, 20, now);
            var same = top.Select((r, i) => (r, i)).Where(x => all.Any(m => m.Id == x.r.Score.MediaId)).ToList();
            Console.WriteLine($"{engine.Name}: same-director titles in Home top-20: " + (same.Count == 0 ? "none" :
                string.Join(", ", same.Select(x => $"#{x.i + 1} (popularity rank {data.PopularityRank[x.r.Score.MediaId]}{(liked.Contains(x.r.Score.MediaId) ? ", already liked" : heldOut.Contains(x.r.Score.MediaId) ? ", counted" : ", not counted")})"))));
        }
        break;
    }
    case "v3-report":
        File.WriteAllText(Path.Combine(outDir, $"{prefix.ToUpperInvariant()}_REPORT.md"), V3Report.Build(outDir, json, prefix, homeExclusion));
        Console.WriteLine($"wrote {Path.Combine(outDir, $"{prefix.ToUpperInvariant()}_REPORT.md")}");
        break;
    case "report":
        File.WriteAllText(Path.Combine(outDir, "BASELINE.md"), Report());
        Console.WriteLine($"wrote {Path.Combine(outDir, "BASELINE.md")}");
        break;
    default:
        Console.WriteLine("commands: synthetic | levels | compare | personas [--write-baseline] | db --conn <cs> [--name n] | latency --conn <cs> | report");
        Console.WriteLine("V2 (B1/B2/B3): v3 | v3-levels | v3-personas | v3-db --conn <cs> [--name n] | v3-latency --conn <cs> | v3-analysis | v3-report");
        break;
}

List<EvaluationResult> Evaluate(EvalDataset data)
{
    var splits = OfflineEvaluator.Splits(data);
    var results = new List<EvaluationResult>();
    foreach (var engine in engines)
        foreach (var surface in new[] { Surface.Home, Surface.Swipe, Surface.ForYou })
        {
            if (engine is PopularityRecommender && surface != Surface.Home) continue; // one reference row is enough
            results.Add(Print(OfflineEvaluator.Evaluate(engine, data, surface, splits)));
        }
    return results;
}

static double? StdDev(IReadOnlyList<double> values)
{
    if (values.Count < 2) return null;
    var mean = values.Average();
    return Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1));
}

static void RefuseProductionDatabase(string connectionString)
{
    if (string.Equals(new NpgsqlConnectionStringBuilder(connectionString).Database, DbDatasetLoader.ProductionDatabase, StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Refusing to analyse the production database in place: run against a restored copy or a replica.");
}

static EvaluationResult Print(EvaluationResult r)
{
    Console.WriteLine($"{r.Engine,-12} {r.Surface,-7} users {r.Users,5}  NDCG@10 {r.NdcgAt10:F4}  R@10 {r.RecallAt10:F4}  R@20 {r.RecallAt20:F4}  Hit@10 {r.HitRateAt10:F3}  NegHit@10 {r.NegativeHitAt10:F3}  ILD {r.IntraListDiversity:F3}  cov {r.CatalogCoverage:P2}  pop {r.PopularityPercentile:F1}  gini {r.ExposureGini:F3}  nov {r.Novelty:F2}  match {r.MatchPercentTop10}");
    return r;
}

void Save<T>(string file, T value)
{
    File.WriteAllText(Path.Combine(outDir, file), JsonSerializer.Serialize(value, json));
    Console.WriteLine($"wrote {Path.Combine(outDir, file)}");
}

T? Load<T>(string file) where T : class =>
    File.Exists(Path.Combine(outDir, file)) ? JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(outDir, file)), json) : null;

string Report()
{
    var md = new StringBuilder("# Recommendation baseline (V1)\n\nGenerated by `CineMatch.Evaluation report` from the JSON files in this folder.\n");
    foreach (var (file, title) in new[] { ("v1-synthetic.json", "Synthetic 12K (latent tastes)"), ("v1-real-copy.json", "Real-data copy"), ("v1-perf-random.json", "Perf 12K (random interactions — sanity check)") })
    {
        if (Load<List<EvaluationResult>>(file) is not { } rows) continue;
        md.Append($"\n## {title}\n\n| Engine | Surface | Users | NDCG@10 | Recall@10 | Recall@20 | HitRate@10 | NegHit@10 | ILD@10 | Coverage | Pop. pct | Gini | Novelty | Match% top-10 (min/med/p90/max) | Relevant in top-500 pool |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (var r in rows)
            md.Append($"| {r.Engine} | {r.Surface} | {r.Users} | {r.NdcgAt10:F4} | {r.RecallAt10:F4} | {r.RecallAt20:F4} | {r.HitRateAt10:F3} | {r.NegativeHitAt10:F3} ({r.UsersWithNegatives}) | {r.IntraListDiversity:F3} | {r.CatalogCoverage:P2} | {r.PopularityPercentile:F1} | {r.ExposureGini:F3} | {r.Novelty:F2} | {Dist(r.MatchPercentTop10)} | {r.RelevantInTop500Pool:P1} |\n");
    }
    if (File.Exists(Path.Combine(outDir, "v1-significance.json")))
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(outDir, "v1-significance.json")));
        var c = doc.RootElement.GetProperty("V1VsPopularity");
        md.Append($"\n## Significance: V1 vs popularity (synthetic, Home, paired bootstrap)\n\nNDCG@10 {c.GetProperty("BaselineNdcg").GetDouble():F4} → {c.GetProperty("CandidateNdcg").GetDouble():F4} (Δ {c.GetProperty("Delta").GetDouble():+0.0000;-0.0000}, {c.GetProperty("RelativeLift").GetDouble():P1}); 95 % CI of Δ [{c.GetProperty("CiLow").GetDouble():+0.0000;-0.0000}, {c.GetProperty("CiHigh").GetDouble():+0.0000;-0.0000}] over {c.GetProperty("Users").GetInt32()} users.\n");
        md.Append("\n## Match % calibration (V1, synthetic, top-50 \"Sana özel\" per user)\n\n| Match % | Items | Later liked |\n|---|---|---|\n");
        foreach (var b in doc.RootElement.GetProperty("MatchCalibration").EnumerateArray())
            md.Append($"| {b.GetProperty("Bucket").GetString()} | {b.GetProperty("Items").GetInt32()} | {b.GetProperty("RelevantRate").GetDouble():P2} |\n");
    }
    if (Load<List<LevelResult>>("v1-levels.json") is { } levels)
    {
        md.Append("\n## Interaction levels (V1, Home, same users and test window)\n\n| Signals | Users | Confidence | NDCG@10 | Recall@10 | HitRate@10 | NegHit@10 | ILD@10 | Top-genre share | Pop. pct | Match% top-10 | Match% all candidates |\n|---|---|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (var l in levels)
            md.Append($"| {l.Signals} | {l.Users} | {l.Confidence} | {l.NdcgAt10:F4} | {l.RecallAt10:F4} | {l.HitRateAt10:F3} | {l.NegativeHitAt10:F3} | {l.IntraListDiversity:F3} | {l.TopGenreShare:F2} | {l.PopularityPercentile:F1} | {Dist(l.MatchTop10)} | {Dist(l.MatchAllCandidates)} |\n");
    }
    if (Load<List<PersonaCheck>>("persona-baseline.v1.json") is { } personas)
    {
        md.Append($"\n## Personas (V1: {personas.Count(p => p.Passed)}/{personas.Count} checks pass)\n\n| | Persona | Check | Expectation | Measured |\n|---|---|---|---|---|\n");
        foreach (var p in personas) md.Append($"| {(p.Passed ? "PASS" : "**FAIL**")} | {p.Persona} | {p.Check} | {p.Expectation} | {p.Detail} |\n");
    }
    if (Load<List<LatencyResult>>("v1-latency.json") is { } latency)
    {
        md.Append("\n## Latency (production services in-process, 12K perf database)\n\n| Surface | User | Interactions | p50 ms | p95 ms | max ms |\n|---|---|---|---|---|---|\n");
        foreach (var l in latency) md.Append($"| {l.Surface} | {l.User} | {l.Interactions} | {l.P50Ms} | {l.P95Ms} | {l.MaxMs} |\n");
    }
    return md.ToString();
}

static string Dist(Distribution d) => $"{d.Min:0}/{d.Median:0}/{d.P90:0}/{d.Max:0}";

string? Arg(string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;
string Required(string name) => Arg(name) ?? throw new ArgumentException($"{name} is required");
