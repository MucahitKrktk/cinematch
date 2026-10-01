namespace CineMatch.Application.Abstractions.Providers;

/// <summary>
/// Source of descriptive metadata (titles, artwork, genres, credits) for movies and TV.
/// Only the catalog sync layer talks to providers; controllers and UI never do.
/// </summary>
public interface IMovieMetadataProvider
{
    /// <summary>Stable key stored with external ids, e.g. "tmdb".</summary>
    string Name { get; }

    /// <summary>Configured discovery listings, imported in order.</summary>
    IReadOnlyList<CatalogPool> DiscoveryPools { get; }

    /// <summary>Trending listings the provider publishes (rank order), read through <see cref="GetPageAsync"/>. Empty = no trends.</summary>
    IReadOnlyList<TrendPool> TrendPools { get; }

    /// <summary>One page of a discovery or trend listing (basic metadata only).</summary>
    Task<ProviderPage> GetPageAsync(CatalogPool pool, int page, CancellationToken cancellationToken);

    /// <summary>Full details for one title, or null when the provider no longer knows it.</summary>
    Task<ProviderMedia?> GetDetailsAsync(string externalId, CancellationToken cancellationToken);
}
