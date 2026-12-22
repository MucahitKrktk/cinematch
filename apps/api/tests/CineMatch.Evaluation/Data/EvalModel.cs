using CineMatch.Domain.Catalog;

namespace CineMatch.Evaluation.Data;

public enum EvalAction
{
    Like,
    Dislike,
    /// <summary>A strong like in the synthetic histories; replayed as a like since favorites were merged into likes.</summary>
    Favorite,
    Watched,
    Watchlist,
    Skip,
}

/// <summary>
/// A catalog title with the metadata a recommender may use. Genres are display names in provider order.
/// <paramref name="VoteCount"/> belongs to the primary rating; unknown for the synthetic catalog (frozen generator).
/// </summary>
public sealed record EvalMedia(
    Guid Id,
    string Title,
    MediaType Type,
    int? Year,
    int? RuntimeMinutes,
    string? Language,
    double Popularity,
    decimal? Rating,
    IReadOnlyList<string> Genres,
    IReadOnlyList<Guid> Directors,
    IReadOnlyList<Guid> Cast,
    bool HasPoster = true,
    int? VoteCount = null);

public sealed record EvalEvent(Guid MediaId, EvalAction Action, DateTime AtUtc);

/// <summary>A user's interactions in chronological order.</summary>
public sealed record EvalUser(Guid Id, string Label, IReadOnlyList<EvalEvent> Events);

/// <summary>Everything an offline run needs; immutable once built.</summary>
public sealed class EvalDataset
{
    public EvalDataset(string name, IReadOnlyList<EvalMedia> catalog, IReadOnlyList<EvalUser> users, IReadOnlyList<Guid>? weeklyTrend = null)
    {
        Name = name;
        Catalog = catalog;
        Users = users;
        WeeklyTrend = weeklyTrend ?? [];
        ById = catalog.ToDictionary(m => m.Id);
        // Same reference as production (CatalogQueries.PopularityCeilingAsync over non-adult titles).
        PopularityCeiling = catalog.Count == 0 ? 1 : catalog.Max(m => m.Popularity);
        ByPopularity = catalog.OrderByDescending(m => m.Popularity).ThenBy(m => m.Id).ToList();
        PopularityRank = ByPopularity.Select((m, i) => (m.Id, Rank: i + 1)).ToDictionary(x => x.Id, x => x.Rank);
    }

    public string Name { get; }
    public IReadOnlyList<EvalMedia> Catalog { get; }
    public IReadOnlyList<EvalUser> Users { get; }

    /// <summary>The provider's weekly trend list (Home's "Bu hafta yükselenler"); empty = popularity stands in.</summary>
    public IReadOnlyList<Guid> WeeklyTrend { get; }

    public IReadOnlyDictionary<Guid, EvalMedia> ById { get; }
    public double PopularityCeiling { get; }
    public IReadOnlyList<EvalMedia> ByPopularity { get; }
    public IReadOnlyDictionary<Guid, int> PopularityRank { get; }
}
