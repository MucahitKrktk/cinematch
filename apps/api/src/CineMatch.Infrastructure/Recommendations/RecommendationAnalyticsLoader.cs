using CineMatch.Application.Recommendations.Analytics;
using CineMatch.Domain.Recommendations;
using CineMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>Which traffic is not real usage: test accounts (by e-mail suffix, evaluated in memory and never output) and request-rate outliers.</summary>
public sealed record TrafficFilter(IReadOnlyList<string> TestEmailSuffixes, int MaxListsPerHour = 100)
{
    public static readonly TrafficFilter Default = new(["@example.com", "@example.org", "@example.net", ".test", "@test.local"]);
}

public sealed record AnalyticsData(
    IReadOnlyList<ShadowRow> Comparisons, IReadOnlyList<HealthRow> Health, IReadOnlyList<ListedItem> Served, IReadOnlyList<ListedItem> Shadow,
    IReadOnlyList<InteractionRow> Interactions, int ExcludedTestUsers, int ExcludedBotUsers);

/// <summary>
/// Reads the measurement tables for a period (read-only). Anonymous comparison rows cannot be filtered by user, so they include all sampled
/// traffic; the user-linked lists (served, shadow) drop test accounts and bot-like users, and the counts are reported.
/// </summary>
public static class RecommendationAnalyticsLoader
{
    public static async Task<AnalyticsData> LoadAsync(
        AppDbContext db, DateTime fromUtc, DateTime toUtc, TrafficFilter filter, TimeSpan outcomeWindow, TimeSpan eventLookback, CancellationToken cancellationToken)
    {
        var comparisons = (await db.ShadowComparisons.AsNoTracking().Where(c => c.CreatedAtUtc >= fromUtc && c.CreatedAtUtc <= toUtc).ToListAsync(cancellationToken))
            .Select(c => new ShadowRow(c.Surface, c.K, c.Overlap, c.SharedCount, c.RankCorrelation, c.ServedLatencyMs, c.ShadowLatencyMs, c.EvidenceBucket,
                c.SourcePopular, c.SourceGenre, c.SourceDirector, c.SourceCast, c.SourceAttributes, c.SourceTrend, c.SourceNeighbor, c.SourceExploration,
                c.TailCount, c.ShadowConfidence, c.LabelNone, c.LabelEarly, c.LabelPersonalized, c.LabelStrong, c.SnapshotVersion, c.CreatedAtUtc)).ToList();

        var health = (await db.RecommendationHealthSamples.AsNoTracking().Where(s => s.SampledAtUtc >= fromUtc && s.SampledAtUtc <= toUtc).ToListAsync(cancellationToken))
            .Select(s => new HealthRow(s.SampledAtUtc, s.WindowSeconds, s.ShadowEnabled, s.SampleRate, s.ImpressionListsQueued, s.ImpressionListsDropped, s.ImpressionRowsWritten,
                s.ImpressionWriteFailures, s.ShadowQueued, s.ShadowDropped, s.ShadowStale, s.ShadowCompleted, s.ShadowFailures, s.ShadowNoSnapshot, s.ObserverFailures,
                s.ImpressionQueueMax, s.ShadowQueueMax, s.SnapshotTitles, s.SnapshotAgeSeconds, s.SnapshotBuildMilliseconds, s.SnapshotRebuilds, s.SnapshotFailures, s.ManagedMemoryMegabytes)).ToList();

        var impressions = (await db.RecommendationImpressions.AsNoTracking().Where(i => i.ShownAtUtc >= fromUtc && i.ShownAtUtc <= toUtc && i.EngineVersion == "v1").ToListAsync(cancellationToken))
            .Select(i => new ListedItem(i.UserId, i.MediaId, i.Surface, i.Position, i.ShownAtUtc, "v1", i.MatchPercent)).ToList();
        var suggestions = (await db.ShadowRecommendations.AsNoTracking().Where(i => i.ShownAtUtc >= fromUtc && i.ShownAtUtc <= toUtc).ToListAsync(cancellationToken))
            .Select(i => new ListedItem(i.UserId, i.MediaId, i.Surface, i.Position, i.ShownAtUtc, i.EngineVersion)).ToList();

        var users = impressions.Select(i => i.UserId).Concat(suggestions.Select(i => i.UserId)).Distinct().ToList();
        var testUsers = new HashSet<Guid>();
        foreach (var chunk in users.Chunk(2_000))
            foreach (var u in await db.Users.AsNoTracking().Where(u => chunk.Contains(u.Id)).Select(u => new { u.Id, u.Email }).ToListAsync(cancellationToken))
                if (filter.TestEmailSuffixes.Any(s => u.Email.EndsWith(s, StringComparison.OrdinalIgnoreCase))) testUsers.Add(u.Id);

        var botUsers = impressions.Where(i => !testUsers.Contains(i.UserId))
            .GroupBy(i => (i.UserId, Hour: i.ShownAtUtc.Ticks / TimeSpan.TicksPerHour))
            .Where(g => g.Select(i => (i.Surface, i.ShownAtUtc)).Distinct().Count() >= filter.MaxListsPerHour)
            .Select(g => g.Key.UserId).ToHashSet();

        var excluded = testUsers.Union(botUsers).ToHashSet();
        var served = impressions.Where(i => !excluded.Contains(i.UserId)).ToList();
        var shadow = suggestions.Where(i => !excluded.Contains(i.UserId)).ToList();

        var kept = served.Select(i => i.UserId).Concat(shadow.Select(i => i.UserId)).Distinct().ToList();
        var events = new List<InteractionRow>();
        var since = fromUtc - eventLookback;
        var until = toUtc + outcomeWindow;
        foreach (var chunk in kept.Chunk(2_000))
            events.AddRange((await db.InteractionEvents.AsNoTracking().Where(e => chunk.Contains(e.UserId) && e.OccurredAtUtc >= since && e.OccurredAtUtc <= until).ToListAsync(cancellationToken))
                .Select(e => new InteractionRow(e.UserId, e.MediaId, e.Type, e.Source, e.OccurredAtUtc)));

        return new AnalyticsData(comparisons, health, served, shadow, events, testUsers.Count, botUsers.Count);
    }
}
