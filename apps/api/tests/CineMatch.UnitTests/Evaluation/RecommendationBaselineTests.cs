using System.Text.Json;
using System.Text.Json.Serialization;
using CineMatch.Application.Recommendations;
using CineMatch.Evaluation.Data;
using CineMatch.Evaluation.Evaluation;
using CineMatch.Evaluation.Personas;
using CineMatch.Evaluation.Recommenders;

namespace CineMatch.UnitTests.Evaluation;

/// <summary>
/// Phase 13A baseline guards. The persona suite and the synthetic benchmark are deterministic; these tests pin V1's
/// current results — including the checks V1 fails — so any change to recommendation behaviour is visible and has to
/// come with a deliberately regenerated baseline (see tests/CineMatch.Evaluation/README.md).
/// </summary>
public sealed class RecommendationBaselineTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new JsonStringEnumConverter() },
    };

    private static IReadOnlyList<PersonaCheck> Baseline()
    {
        using var stream = typeof(PersonaSuite).Assembly.GetManifestResourceStream("persona-baseline.v1.json")
            ?? throw new InvalidOperationException("persona-baseline.v1.json is not embedded");
        return JsonSerializer.Deserialize<List<PersonaCheck>>(stream, Json)!;
    }

    [Fact]
    public void V1_matches_its_recorded_persona_baseline_including_known_failures()
    {
        var baseline = Baseline();
        // The recorded baseline predates the Phase 13C Home rule (liked/rated titles hidden): it stays pinned to the legacy rule.
        var current = PersonaSuite.Run(new V1Recommender(HomeExclusionMode.Legacy));

        Assert.Equal(baseline.Select(b => (b.Persona, b.Check)), current.Select(c => (c.Persona, c.Check)));
        foreach (var (b, c) in baseline.Zip(current))
            Assert.True(b.Passed == c.Passed && b.Value == c.Value,
                $"{c.Persona}/{c.Check}: baseline {(b.Passed ? "PASS" : "FAIL")} {b.Value}, now {(c.Passed ? "PASS" : "FAIL")} {c.Value} ({c.Detail})");
        // The known V1 weaknesses stay on record until an engine actually fixes them.
        Assert.Contains(baseline, b => !b.Passed);
    }

    [Fact]
    public void The_synthetic_dataset_is_identical_on_every_build()
    {
        var a = SyntheticDataset.Build(users: 50, heavyUsers: 2, veryHeavyUsers: 0);
        var b = SyntheticDataset.Build(users: 50, heavyUsers: 2, veryHeavyUsers: 0);

        Assert.Equal(a.Catalog, b.Catalog, (x, y) => x.Id == y.Id && x.Popularity == y.Popularity && x.Rating == y.Rating && x.Genres.SequenceEqual(y.Genres) && x.Directors.SequenceEqual(y.Directors));
        Assert.Equal(a.Users.SelectMany(u => u.Events), b.Users.SelectMany(u => u.Events));
    }

    [Fact]
    public void Metrics_follow_their_definitions()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var relevant = new HashSet<Guid> { a, c };
        IReadOnlyList<Guid> ranked = [b, a, c];

        Assert.Equal(0.5, CineMatch.Evaluation.Metrics.RankingMetrics.Recall(ranked, relevant, 2));
        Assert.Equal((1 / Math.Log2(3) + 1 / Math.Log2(4)) / (1 + 1 / Math.Log2(3)), CineMatch.Evaluation.Metrics.RankingMetrics.Ndcg(ranked, relevant, 10), 10);
        Assert.Equal(1.0, CineMatch.Evaluation.Metrics.RankingMetrics.IntraListDiversity([["Dram"], ["Komedi"]]));
        Assert.Equal(0.0, CineMatch.Evaluation.Metrics.RankingMetrics.Gini([3, 3, 3]), 10);
        Assert.Equal(new Distribution(1, 3, 4.6, 5), Distribution.Of([5, 1, 3, 2, 4]));
    }
}
