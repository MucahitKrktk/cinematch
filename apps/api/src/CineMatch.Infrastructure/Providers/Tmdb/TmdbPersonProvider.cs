using System.Globalization;
using CineMatch.Application.Abstractions.Providers;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Providers.Tmdb;

/// <summary>
/// TMDB implementation of <see cref="IPersonProvider"/> (GET person/{id}). The biography is asked in the catalog language and,
/// when TMDB has none, in the fallback language; the answer says which one it is.
/// </summary>
internal sealed class TmdbPersonProvider(IHttpClientFactory httpClientFactory, IOptions<TmdbOptions> options, TimeProvider timeProvider) : IPersonProvider
{
    private const int CacheCapacity = 5_000;
    private readonly TmdbOptions _options = options.Value;
    private readonly TtlCache<PersonProfile?> _cache = new(timeProvider, CacheCapacity);

    public string ProviderName => TmdbMetadataProvider.ProviderName;

    public Task<PersonProfile?> GetProfileAsync(string externalId, CancellationToken cancellationToken) =>
        int.TryParse(externalId, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? _cache.GetAsync(externalId, () => LoadAsync(id), _options.ExtrasCacheTtl, _options.WatchProvidersFailureTtl, cancellationToken)
            : Task.FromResult<PersonProfile?>(null);

    private async Task<PersonProfile?> LoadAsync(int id)
    {
        var client = new TmdbClient(httpClientFactory.CreateClient(TmdbMetadataProvider.HttpClientName), options);
        var person = await client.GetPersonAsync(id, _options.Language, CancellationToken.None);
        if (person is null || person.Adult) return null;

        var biography = Clean(person.Biography);
        var language = biography is null ? null : Code(_options.Language);
        if (biography is null && !string.IsNullOrWhiteSpace(_options.FallbackLanguage))
        {
            biography = Clean((await client.GetPersonAsync(id, _options.FallbackLanguage, CancellationToken.None))?.Biography);
            if (biography is not null) language = Code(_options.FallbackLanguage);
        }

        return new PersonProfile(biography, language, Clean(person.KnownForDepartment), Date(person.Birthday), Date(person.Deathday), Clean(person.PlaceOfBirth));
    }

    private static string Code(string language) => language.Split('-')[0].ToLowerInvariant();
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static DateOnly? Date(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}
