using System.Linq.Expressions;
using CineMatch.Domain.Catalog;

namespace CineMatch.Application.Seo;

/// <summary>
/// Which titles deserve to be found in a search engine: not adult, with a poster, a real overview and the enrichment data
/// (full details applied, at least one genre). The sitemaps list exactly these, and a page for any other title asks not to
/// be indexed. One definition, used as a query and, compiled, on a loaded title.
/// </summary>
public sealed class SeoEligibility(int minOverviewLength)
{
    private readonly Lazy<Func<Media, bool>> _compiled = new(() => Predicate(minOverviewLength).Compile());

    public static Expression<Func<Media, bool>> Predicate(int minOverviewLength) => m =>
        !m.IsAdult
        && m.PosterPath != null
        && m.Overview != null && m.Overview.Length >= minOverviewLength
        && m.DetailsSyncedAtUtc != null
        && m.Genres.Any();

    public Expression<Func<Media, bool>> Query => Predicate(minOverviewLength);

    /// <summary>For a title loaded with its genres.</summary>
    public bool IsIndexable(Media media) => _compiled.Value(media);
}
