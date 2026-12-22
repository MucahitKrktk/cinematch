using System.Text.Json;
using System.Text.Json.Serialization;

namespace CineMatch.Infrastructure.Providers.Tmdb;

/* Only the fields CineMatch uses are modelled; everything else in the payload is ignored and never stored. */

internal static class TmdbJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };
}

internal sealed record TmdbListResponse(int Page, int TotalPages, IReadOnlyList<TmdbListItem> Results);

internal sealed record TmdbListItem(
    int Id,
    string? MediaType,
    string? Title,
    string? Name,
    string? OriginalTitle,
    string? OriginalName,
    string? Overview,
    string? ReleaseDate,
    string? FirstAirDate,
    int[]? GenreIds,
    string? OriginalLanguage,
    string[]? OriginCountry,
    string? PosterPath,
    string? BackdropPath,
    double Popularity,
    decimal VoteAverage,
    int VoteCount,
    bool Adult);

internal sealed record TmdbGenre(int Id, string Name);

internal sealed record TmdbCountry([property: JsonPropertyName("iso_3166_1")] string Iso31661);

internal sealed record TmdbCast(int Id, string Name, string? Character, int Order, string? ProfilePath);

internal sealed record TmdbCrew(int Id, string Name, string? Job, string? ProfilePath);

internal sealed record TmdbCredits(IReadOnlyList<TmdbCast>? Cast, IReadOnlyList<TmdbCrew>? Crew);

internal sealed record TmdbCreator(int Id, string Name, string? ProfilePath);

internal sealed record TmdbExternalIds(string? ImdbId);

internal sealed record TmdbEpisode(int? Runtime);

internal sealed record TmdbDetails(
    int Id,
    string? Title,
    string? Name,
    string? OriginalTitle,
    string? OriginalName,
    string? Overview,
    string? Tagline,
    string? ReleaseDate,
    string? FirstAirDate,
    int? Runtime,
    int[]? EpisodeRunTime,
    TmdbEpisode? LastEpisodeToAir,
    IReadOnlyList<TmdbGenre>? Genres,
    string? OriginalLanguage,
    string[]? OriginCountry,
    IReadOnlyList<TmdbCountry>? ProductionCountries,
    string? PosterPath,
    string? BackdropPath,
    double Popularity,
    decimal VoteAverage,
    int VoteCount,
    bool Adult,
    string? Status,
    string? ImdbId,
    TmdbCredits? Credits,
    TmdbExternalIds? ExternalIds,
    IReadOnlyList<TmdbCreator>? CreatedBy,
    TmdbRecommendations? Recommendations = null);

/// <summary>First page (20 titles) of what members who liked a title also liked, closest first.</summary>
internal sealed record TmdbRecommendations(IReadOnlyList<TmdbRecommendation>? Results);

internal sealed record TmdbRecommendation(int Id, string? MediaType);

/// <summary>GET {movie|tv}/{id}/watch/providers: availability per country, keyed by ISO 3166-1 code (data supplied by JustWatch).</summary>
internal sealed record TmdbWatchProviders(IReadOnlyDictionary<string, TmdbCountryProviders>? Results);

/// <param name="Link">TMDB's page for the title in this country (it lists every provider); TMDB does not give per-provider links.</param>
internal sealed record TmdbCountryProviders(
    string? Link,
    IReadOnlyList<TmdbProviderEntry>? Flatrate,
    IReadOnlyList<TmdbProviderEntry>? Free,
    IReadOnlyList<TmdbProviderEntry>? Ads,
    IReadOnlyList<TmdbProviderEntry>? Rent,
    IReadOnlyList<TmdbProviderEntry>? Buy);

internal sealed record TmdbProviderEntry(int ProviderId, string? ProviderName, string? LogoPath, int? DisplayPriority);

/// <summary>GET {movie|tv}/{id}/videos.</summary>
internal sealed record TmdbVideos(IReadOnlyList<TmdbVideo>? Results);

/// <param name="Iso6391">Language of the clip.</param>
internal sealed record TmdbVideo(string? Key, string? Site, string? Type, string? Name, bool Official, [property: System.Text.Json.Serialization.JsonPropertyName("iso_639_1")] string? Iso6391, string? PublishedAt);

/// <summary>GET person/{id}.</summary>
internal sealed record TmdbPerson(int Id, string? Biography, string? Birthday, string? Deathday, string? PlaceOfBirth, string? KnownForDepartment, bool Adult);
