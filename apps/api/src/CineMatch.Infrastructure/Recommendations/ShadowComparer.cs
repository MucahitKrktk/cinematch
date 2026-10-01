using System.Diagnostics;
using CineMatch.Application.Recommendations.Observation;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Recommendations;
using CineMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>The anonymous comparison row plus (optionally) the titles the shadow engine would have suggested.</summary>
public sealed record ShadowResult(ShadowComparison Comparison, IReadOnlyList<ShadowRecommendation> Suggestions);

/// <summary>Computes what V2 would have served for the same request and reduces the two lists to an anonymous <see cref="ShadowComparison"/>.</summary>
public static class ShadowComparer
{
    public const string ShadowVersion = "v2-b3";

    public static async Task<ShadowResult> CompareAsync(
        AppDbContext db, V2CatalogSnapshot snapshot, ServedRecommendations served, DateTime nowUtc, bool recordLists, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var states = await db.UserMediaInteractions.AsNoTracking().Where(i => i.UserId == served.UserId).ToListAsync(cancellationToken);
        var events = await db.InteractionEvents.AsNoTracking().Where(e => e.UserId == served.UserId).OrderBy(e => e.OccurredAtUtc).ToListAsync(cancellationToken);
        var user = UserStateV2.From(states, events, served.UserId.ToString("N"));
        var recommendations = snapshot.Pipeline.Recommend(user, ToEngineSurface(served.Surface), served.Items.Count, served.ShownAtUtc);
        var shadowMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;

        var comparison = ShadowMetrics.Compare(served.Items.Select(i => i.MediaId).ToList(), recommendations.Select(r => r.Score.MediaId).ToList());

        var sources = new Dictionary<string, int>();
        foreach (var flag in Enum.GetValues<CandidateSource>().Where(f => f != CandidateSource.None))
            sources[flag.ToString()] = recommendations.Count(r => r.Sources.HasFlag(flag));

        // Percentages stay off until a calibration table built from real outcomes exists: only the confidence labels are recorded.
        var labels = new Dictionary<string, int>();
        foreach (var r in recommendations)
        {
            var display = MatchPresenter.Present(r.Score, table: null, MatchDisplayMode.Label);
            var key = display.Kind == MatchKind.None ? "None" : display.Label.ToString();
            labels[key] = labels.GetValueOrDefault(key) + 1;
        }

        var comparisonRow = ShadowComparison.Create(
            served.Surface, served.EngineVersion, ShadowVersion, comparison.K, comparison.Overlap, comparison.Shared, comparison.RankCorrelation,
            served.EngineLatencyMs, shadowMs, ShadowMetrics.EvidenceBucket(states.Count(s => s.HasState)), sources,
            tail: recommendations.Count(r => !r.Sources.HasFlag(CandidateSource.Popular)),
            shadowConfidence: recommendations.Count == 0 ? 0 : recommendations[0].Score.Confidence,
            labels, ShadowMetrics.Spread(served.Items.Where(i => i.MatchPercent is not null).Select(i => i.MatchPercent!.Value)),
            snapshot.Version, snapshot.TitleCount, nowUtc);

        var suggestions = recordLists
            ? recommendations.Select((r, i) => ShadowRecommendation.Create(
                served.UserId, r.Score.MediaId, served.Surface, i + 1, ShadowVersion, (int)r.Sources, r.Score.Affinity, r.Score.Confidence, (int)r.Score.State, served.ShownAtUtc)).ToList()
            : [];
        return new ShadowResult(comparisonRow, suggestions);
    }

    public static SurfaceV2 ToEngineSurface(RecommendationSurface surface) => surface switch
    {
        RecommendationSurface.Home => SurfaceV2.Home,
        RecommendationSurface.Swipe => SurfaceV2.Swipe,
        _ => SurfaceV2.ForYou,
    };
}
