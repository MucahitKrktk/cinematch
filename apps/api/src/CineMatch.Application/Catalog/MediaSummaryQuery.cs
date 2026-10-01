using CineMatch.Application.Abstractions;
using CineMatch.Domain.Catalog;

namespace CineMatch.Application.Catalog;

/// <summary>Flat projection loaded from the database before ranking / mapping to <see cref="MediaSummaryDto"/>.</summary>
public sealed record MediaSummaryRow(
    Guid Id,
    MediaType Type,
    string Title,
    int? Year,
    int? RuntimeMinutes,
    string? PosterPath,
    string? BackdropPath,
    string? Tagline,
    double Popularity,
    IReadOnlyList<string> Genres,
    IReadOnlyList<RatingDto> Ratings)
{
    public const int MaxGenres = 3;

    /// <summary>Preferred rating source when several exist.</summary>
    private static readonly string[] RatingSourcePriority = ["IMDb", "TMDB"];

    public RatingDto? PrimaryRating => PickPrimaryRating(Ratings);

    public static RatingDto? PickPrimaryRating(IEnumerable<RatingDto> ratings) =>
        ratings.OrderBy(r => SourceRank(r.Source)).FirstOrDefault();

    private static int SourceRank(string source)
    {
        var index = Array.IndexOf(RatingSourcePriority, source);
        return index < 0 ? int.MaxValue : index;
    }

    public MediaSummaryDto ToDto(IArtworkUrlResolver artwork) =>
        new(
            Id,
            Type,
            Title,
            Year,
            RuntimeMinutes,
            artwork.Poster(PosterPath, ArtworkSize.Large),
            artwork.Poster(PosterPath, ArtworkSize.Small),
            artwork.Backdrop(BackdropPath, ArtworkSize.Large),
            artwork.Backdrop(BackdropPath, ArtworkSize.Small),
            Tagline,
            Genres.Take(MaxGenres).ToList(),
            PrimaryRating);
}

public static class MediaSummaryQuery
{
    public static IQueryable<MediaSummaryRow> SelectSummaryRows(this IQueryable<Domain.Catalog.Media> media) =>
        media.Select(m => new MediaSummaryRow(
            m.Id,
            m.Type,
            m.Title,
            m.ReleaseYear,
            m.RuntimeMinutes,
            m.PosterPath,
            m.BackdropPath,
            m.Tagline,
            m.Popularity,
            m.Genres.OrderBy(g => g.Position).Select(g => g.Genre.Name).ToList(),
            m.Ratings.Select(r => new RatingDto(r.Source, r.Value)).ToList()));
}
