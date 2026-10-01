using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Catalog;
using CineMatch.Infrastructure.Persistence;
using CineMatch.Infrastructure.Recommendations;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Evaluation.Recommenders;

/// <summary>
/// The V2 pipeline read straight from the application database, the way a production V2 would run (shadow only, never
/// served): a per-catalog snapshot (<see cref="CatalogIndexV2"/>, built once after a sync) and, per request, the
/// user's interaction states and append-only event log. Used for V2 latency and for the parity test.
/// </summary>
public static class V2Shadow
{
    public static Task<RecommenderV2> SnapshotAsync(AppDbContext db, EngineV2Options options) =>
        V2SnapshotBuilder.BuildAsync(db, options, CancellationToken.None);

    public static async Task<IReadOnlyList<RecommendationV2>> RecommendAsync(
        AppDbContext db, RecommenderV2 pipeline, Guid userId, SurfaceV2 surface, int count, DateTime nowUtc, string? seedKey = null)
    {
        var states = await db.UserMediaInteractions.AsNoTracking().Where(i => i.UserId == userId).ToListAsync();
        var events = await db.InteractionEvents.AsNoTracking().Where(e => e.UserId == userId).OrderBy(e => e.OccurredAtUtc).ToListAsync();
        return pipeline.Recommend(UserStateV2.From(states, events, seedKey ?? userId.ToString("N")), surface, count, nowUtc);
    }

    public static Task<List<TitleFeatures>> FeaturesAsync(IQueryable<Media> query) => V2SnapshotBuilder.LoadFeaturesAsync(query, CancellationToken.None);
}
