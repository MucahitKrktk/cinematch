using CineMatch.Domain.Catalog;

namespace CineMatch.Application.Catalog;

public sealed record RatingDto(string Source, decimal Value);

/// <summary>Compact media representation shared by all listing surfaces (home rows, search, library).</summary>
public sealed record MediaSummaryDto(
    Guid Id,
    MediaType Type,
    string Title,
    int? Year,
    int? RuntimeMinutes,
    string? PosterUrl,
    string? PosterSmallUrl,
    string? BackdropUrl,
    string? BackdropSmallUrl,
    string? Tagline,
    IReadOnlyList<string> Genres,
    RatingDto? Rating);
