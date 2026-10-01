using CineMatch.Application.Catalog;
using CineMatch.Application.Library;
using CineMatch.Application.Taste;

namespace CineMatch.Application.Profile;

public sealed record TasteProfileDto(
    TasteStage Stage,
    int SignalCount,
    int PositiveCount,
    IReadOnlyList<GenreShare> TopGenres,
    IReadOnlyList<GenreShare> LessPreferred,
    IReadOnlyList<BucketShare>? Eras,
    IReadOnlyList<BucketShare>? Runtimes,
    TypeShare? Types,
    RatingTendency? Ratings,
    IReadOnlyList<MediaSummaryDto> Representative);

public sealed record ProfileDto(
    Guid Id,
    string DisplayName,
    DateTime MemberSinceUtc,
    LibraryCountsDto Counts,
    TasteProfileDto Taste);
