using System.Text.Json;
using System.Text.Json.Serialization;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;

namespace CineMatch.Infrastructure.Providers.Development;

/// <summary>
/// Local/test fallback when TMDB credentials are absent: serves the small embedded catalog
/// (<c>dev-catalog.json</c>) through the same contract as the real provider. Never used in production.
/// </summary>
public sealed class DevelopmentCatalogProvider : IMovieMetadataProvider
{
    public const string ProviderName = "development";
    private const string ResourceName = "CineMatch.Infrastructure.Providers.Development.dev-catalog.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Lazy<Task<IReadOnlyList<ProviderMedia>>> _catalog = new(LoadAsync);

    public string Name => ProviderName;

    public IReadOnlyList<CatalogPool> DiscoveryPools { get; } = [new("development", 1)];

    /// <summary>Stand-in lists so the Trends screen works offline: week = popularity, day = newest first.</summary>
    public IReadOnlyList<TrendPool> TrendPools { get; } =
    [
        .. from window in new[] { TrendWindow.Day, TrendWindow.Week }
           from scope in new[] { TrendScope.All, TrendScope.Movie, TrendScope.TvShow }
           select new TrendPool(window, scope, new CatalogPool($"development-trending-{scope}-{window}", 1)),
    ];

    public async Task<ProviderPage> GetPageAsync(CatalogPool pool, int page, CancellationToken cancellationToken)
    {
        IReadOnlyList<ProviderMedia> items = page == 1 ? await _catalog.Value : [];
        if (TrendPools.FirstOrDefault(t => t.Pool.Name == pool.Name) is { } trend)
        {
            var ofScope = items.Where(i => trend.Scope switch
            {
                TrendScope.Movie => i.Metadata.Type == MediaType.Movie,
                TrendScope.TvShow => i.Metadata.Type == MediaType.TvShow,
                _ => true,
            });
            items = (trend.Window == TrendWindow.Day
                    ? ofScope.OrderByDescending(i => i.Metadata.ReleaseYear).ThenByDescending(i => i.Metadata.Popularity)
                    : ofScope.OrderByDescending(i => i.Metadata.Popularity))
                .ThenBy(i => i.ExternalId, StringComparer.Ordinal)
                .ToList();
        }
        return new ProviderPage(items, page, TotalPages: 1, Skipped: 0);
    }

    public async Task<ProviderMedia?> GetDetailsAsync(string externalId, CancellationToken cancellationToken) =>
        (await _catalog.Value).FirstOrDefault(m => m.ExternalId == externalId);

    private static async Task<IReadOnlyList<ProviderMedia>> LoadAsync()
    {
        await using var stream = typeof(DevelopmentCatalogProvider).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' is missing.");
        var file = await JsonSerializer.DeserializeAsync<CatalogFile>(stream, JsonOptions)
            ?? throw new InvalidOperationException("Development catalog is empty.");

        return file.Items.Select(Map).ToList();
    }

    private static ProviderMedia Map(CatalogItem item) => new(
        item.ExternalId,
        new MediaMetadata(
            item.Type,
            item.Title,
            OriginalTitle: item.Title,
            item.LocalizedTitle,
            item.Overview,
            item.Tagline,
            ReleaseDate: null,
            item.Year,
            item.RuntimeMinutes,
            OriginalLanguage: null,
            OriginCountries: null,
            item.PosterPath,
            item.BackdropPath,
            item.Popularity,
            IsAdult: false,
            Status: null),
        IsComplete: true,
        item.Genres.Select(g => new ProviderGenre(g.ExternalId, g.Name)).ToList(),
        item.Credits.Select(c => new ProviderCredit(new ProviderPerson(c.Person.ExternalId, c.Person.Name, null), c.Role, c.Character)).ToList(),
        item.Ratings.Select(r => new ProviderRating(r.Source, r.Value, r.VoteCount)).ToList(),
        item.CrossReferences?.Select(r => new ExternalMediaRef(r.Provider, r.ExternalId)).ToList() ?? []);

    private sealed record CatalogFile(IReadOnlyList<CatalogItem> Items);

    private sealed record CatalogItem(
        string ExternalId,
        MediaType Type,
        string Title,
        string? LocalizedTitle,
        int? Year,
        int? RuntimeMinutes,
        string? Tagline,
        string? Overview,
        string? PosterPath,
        string? BackdropPath,
        double Popularity,
        IReadOnlyList<CatalogGenre> Genres,
        IReadOnlyList<CatalogCredit> Credits,
        IReadOnlyList<CatalogRating> Ratings,
        IReadOnlyList<CatalogReference>? CrossReferences);

    private sealed record CatalogGenre(string ExternalId, string Name);

    private sealed record CatalogPerson(string ExternalId, string Name);

    private sealed record CatalogCredit(CatalogPerson Person, CreditRole Role, string? Character);

    private sealed record CatalogRating(string Source, decimal Value, int? VoteCount);

    private sealed record CatalogReference(string Provider, string ExternalId);
}
