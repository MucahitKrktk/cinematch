namespace CineMatch.Domain.Catalog;

/// <summary>
/// Provider-agnostic descriptive fields applied to a <see cref="Media"/> during sync.
/// Artwork paths are provider-relative (e.g. "/abc.jpg") or absolute URLs; URLs are built by the artwork resolver.
/// </summary>
public sealed record MediaMetadata(
    MediaType Type,
    string Title,
    string? OriginalTitle,
    string? LocalizedTitle,
    string? Overview,
    string? Tagline,
    DateOnly? ReleaseDate,
    int? ReleaseYear,
    int? RuntimeMinutes,
    string? OriginalLanguage,
    IReadOnlyList<string>? OriginCountries,
    string? PosterPath,
    string? BackdropPath,
    double Popularity,
    bool IsAdult,
    string? Status);
