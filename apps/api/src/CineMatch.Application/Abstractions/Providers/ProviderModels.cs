using CineMatch.Domain.Catalog;

namespace CineMatch.Application.Abstractions.Providers;

/// <summary>Identifies a media item inside one external provider.</summary>
public sealed record ExternalMediaRef(string Provider, string ExternalId);

/// <summary>Provider genres are mapped to canonical slugs by the provider adapter.</summary>
public sealed record ProviderGenre(string Slug, string Name);

public sealed record ProviderPerson(string ExternalId, string Name, string? ProfileImagePath);

public sealed record ProviderCredit(ProviderPerson Person, CreditRole Role, string? Character);

/// <summary>Aggregate rating normalized to a 0-10 scale.</summary>
public sealed record ProviderRating(string Source, decimal Value, int? VoteCount);

/// <param name="IsComplete">
/// True for detail payloads (runtime, tagline, credits…). Discovery listings are partial and never erase richer stored data.
/// </param>
/// <param name="CrossReferences">Ids of the same title in other providers (e.g. IMDb), used for matching and secondary sources.</param>
/// <param name="SimilarExternalIds">The provider's "people also liked" list, closest first; null when the payload carries none (listings).</param>
public sealed record ProviderMedia(
    string ExternalId,
    MediaMetadata Metadata,
    bool IsComplete,
    IReadOnlyList<ProviderGenre> Genres,
    IReadOnlyList<ProviderCredit> Credits,
    IReadOnlyList<ProviderRating> Ratings,
    IReadOnlyList<ExternalMediaRef> CrossReferences,
    IReadOnlyList<string>? SimilarExternalIds = null);

/// <summary>A named discovery listing (e.g. "movie-popular") and how many pages of it to import.</summary>
public sealed record CatalogPool(string Name, int MaxPages);

/// <summary>A provider trending list (e.g. TMDB trending/movie/day) and the discovery-style pool that pages it.</summary>
public sealed record TrendPool(TrendWindow Window, TrendScope Scope, CatalogPool Pool);

/// <param name="Skipped">Items the adapter rejected (adult, no artwork, excluded genres).</param>
public sealed record ProviderPage(IReadOnlyList<ProviderMedia> Items, int Page, int TotalPages, int Skipped);

/// <summary>
/// Raised by adapters for failures that retrying cannot fix (bad credentials, misconfiguration):
/// the sync run stops instead of hammering the provider.
/// </summary>
public sealed class CatalogProviderException(string message, bool isFatal, Exception? inner = null) : Exception(message, inner)
{
    public bool IsFatal { get; } = isFatal;
}

public enum StreamingOfferType
{
    Subscription = 1,
    Free = 2,
    Rent = 3,
    Buy = 4,
    /// <summary>Free to watch with advertising.</summary>
    Ads = 5,
}

/// <param name="Url">Where to watch it at that service, only when the source gives a link for that service; never constructed.</param>
public sealed record StreamingOffer(string Service, StreamingOfferType Type, string CountryCode, string? Url, string? LogoUrl);

/// <param name="InfoUrl">The source's own page listing every option for the title in the country (not a link to one service); null when none was given.</param>
public sealed record StreamingAvailability(IReadOnlyList<StreamingOffer> Offers, string? InfoUrl);

public sealed record ExternalReview(string Source, string Author, string Body, decimal? Rating, string? Url, DateTime? PublishedAtUtc);

/// <summary>A trailer hosted on YouTube. <paramref name="Language"/> is the ISO 639-1 code the source gives ("tr", "en").</summary>
public sealed record MediaTrailer(string YouTubeKey, string? Name, string? Language);

/// <summary>Biographical details of a person. Every field may be missing; the name and photo come from the catalog.</summary>
public sealed record PersonProfile(string? Biography, string? BiographyLanguage, string? KnownFor, DateOnly? Birthday, DateOnly? Deathday, string? PlaceOfBirth);
