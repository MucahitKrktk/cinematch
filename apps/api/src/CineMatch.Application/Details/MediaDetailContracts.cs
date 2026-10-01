using CineMatch.Application.Catalog;
using CineMatch.Application.Interactions;
using CineMatch.Application.Recommendations;
using CineMatch.Domain.Catalog;

namespace CineMatch.Application.Details;

public sealed record CreditDto(Guid PersonId, string Name, CreditRole Role, string? Character, string? ProfileUrl);

/// <summary>Only ids the application uses (links, secondary providers); internal/dev ids are never exposed.</summary>
public sealed record ExternalIdDto(string Provider, string ExternalId);

public sealed record MatchDto(int MatchPercent, MatchConfidence Confidence, RecommendationReason Reason);

public sealed record MediaDetailDto(
    Guid Id,
    MediaType Type,
    string Title,
    string? OriginalTitle,
    string? Overview,
    string? Tagline,
    int? Year,
    DateOnly? ReleaseDate,
    int? RuntimeMinutes,
    IReadOnlyList<string> Genres,
    IReadOnlyList<string> Countries,
    string? OriginalLanguage,
    string? Status,
    string? PosterUrl,
    string? PosterSmallUrl,
    string? BackdropUrl,
    string? BackdropSmallUrl,
    RatingDto? Rating,
    int? VoteCount,
    IReadOnlyList<CreditDto> Credits,
    IReadOnlyList<ExternalIdDto> ExternalIds,
    MatchDto Match,
    /// <summary>Null for anonymous viewers.</summary>
    InteractionStateDto? UserState,
    /// <summary>False while full details (runtime, credits…) have not been fetched yet.</summary>
    bool DetailsComplete);

public enum AvailabilityStatus
{
    /// <summary>No streaming data source is integrated yet.</summary>
    NotConfigured = 0,
    Available = 1,
    /// <summary>The source answered but has no offers for this country.</summary>
    NoOffers = 2,
    /// <summary>The source failed; try later.</summary>
    Unavailable = 3,
}

/// <param name="Url">A link to that service only if the source supplied one; the UI never builds one.</param>
public sealed record StreamingOfferDto(string Service, string Type, string? Url, string? LogoUrl);

/// <param name="InfoUrl">The source's page listing all options for the title (TMDB, powered by JustWatch); null when not given.</param>
public sealed record AvailabilityDto(AvailabilityStatus Status, string CountryCode, IReadOnlyList<StreamingOfferDto> Offers, string? InfoUrl = null);
