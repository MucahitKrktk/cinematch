using CineMatch.Domain.Common;

namespace CineMatch.Domain.Catalog;

/// <summary>A movie or TV show. Metadata originates from external providers via the sync layer.</summary>
public sealed class Media : Entity, IAuditable
{
    private readonly List<MediaGenre> _genres = [];
    private readonly List<MediaCredit> _credits = [];
    private readonly List<MediaRating> _ratings = [];
    private readonly List<MediaExternalId> _externalIds = [];

    private Media() { }

    public const int MaxOverviewLength = 4000;
    public const int MaxTitleLength = 300;
    public const int MaxTaglineLength = 500;

    public MediaType Type { get; private set; }
    public string Title { get; private set; } = null!;
    public string? OriginalTitle { get; private set; }
    public string? LocalizedTitle { get; private set; }
    public string? Overview { get; private set; }
    public string? Tagline { get; private set; }
    public DateOnly? ReleaseDate { get; private set; }
    public int? ReleaseYear { get; private set; }
    public int? RuntimeMinutes { get; private set; }
    public string? OriginalLanguage { get; private set; }
    public string[] OriginCountries { get; private set; } = [];
    public string? PosterPath { get; private set; }
    public string? BackdropPath { get; private set; }
    public double Popularity { get; private set; }
    public bool IsAdult { get; private set; }
    public string? Status { get; private set; }

    /// <summary>Normalized titles for search (see <see cref="Common.SearchText"/>).</summary>
    public string SearchText { get; private set; } = "";

    /// <summary>Last time any provider listing (discovery) touched this title.</summary>
    public DateTime? LastSyncedAtUtc { get; private set; }

    /// <summary>Last time full details (runtime, tagline, credits…) were applied; null = never enriched.</summary>
    public DateTime? DetailsSyncedAtUtc { get; private set; }

    /// <summary>Set when a feature (e.g. Movie Detail) wants details soon; enrichment serves these first.</summary>
    public DateTime? EnrichmentRequestedAtUtc { get; private set; }

    /// <summary>Provider whose complete details were last applied; details from another provider are re-fetched.</summary>
    public string? DetailsProvider { get; private set; }

    /// <summary>Last time the provider was asked for this title's "people also liked" list; null = details predate that data.</summary>
    public DateTime? SimilarSyncedAtUtc { get; private set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public IReadOnlyCollection<MediaGenre> Genres => _genres;
    public IReadOnlyCollection<MediaCredit> Credits => _credits;
    public IReadOnlyCollection<MediaRating> Ratings => _ratings;
    public IReadOnlyCollection<MediaExternalId> ExternalIds => _externalIds;

    public static Media Create(MediaMetadata metadata, bool complete, DateTime syncedAtUtc)
    {
        var media = new Media();
        media.ApplyMetadata(metadata, complete, syncedAtUtc);
        return media;
    }

    /// <summary>
    /// Applies provider metadata. Discovery listings are partial (<paramref name="complete"/> = false):
    /// their missing values never erase richer data captured earlier by detail enrichment.
    /// </summary>
    public void ApplyMetadata(MediaMetadata metadata, bool complete, DateTime syncedAtUtc, string? provider = null)
    {
        if (string.IsNullOrWhiteSpace(metadata.Title))
            throw new DomainException("Media title is required.");
        if (metadata.RuntimeMinutes is < 0)
            throw new DomainException("Runtime cannot be negative.");

        Type = metadata.Type;
        // Enrichment may have replaced a name the provider only has in a non-Latin script with a readable
        // fallback-language one; a later listing (which still carries the raw name) must not put it back.
        var keepsReadableTitle = !complete && Common.LatinScript.IsLatin(Title) && !string.IsNullOrEmpty(Title) && !Common.LatinScript.IsLatin(metadata.Title);
        if (!keepsReadableTitle) Title = TextLimit.Clip(metadata.Title, MaxTitleLength)!;
        Popularity = Math.Max(0, metadata.Popularity);
        IsAdult = metadata.IsAdult;

        OriginalTitle = Pick(TextLimit.Clip(metadata.OriginalTitle, MaxTitleLength), OriginalTitle);
        LocalizedTitle = Pick(TextLimit.Clip(metadata.LocalizedTitle, MaxTitleLength), LocalizedTitle);
        Overview = Pick(Truncate(metadata.Overview, MaxOverviewLength), Overview);
        Tagline = Pick(TextLimit.Clip(metadata.Tagline, MaxTaglineLength), Tagline);
        ReleaseDate = complete ? metadata.ReleaseDate : metadata.ReleaseDate ?? ReleaseDate;
        ReleaseYear = complete
            ? metadata.ReleaseYear ?? metadata.ReleaseDate?.Year
            : metadata.ReleaseYear ?? metadata.ReleaseDate?.Year ?? ReleaseYear;
        RuntimeMinutes = complete ? metadata.RuntimeMinutes : metadata.RuntimeMinutes ?? RuntimeMinutes;
        OriginalLanguage = Pick(metadata.OriginalLanguage, OriginalLanguage);
        if (complete || metadata.OriginCountries is { Count: > 0 })
            OriginCountries = metadata.OriginCountries?.ToArray() ?? [];
        PosterPath = Pick(metadata.PosterPath, PosterPath);
        BackdropPath = Pick(metadata.BackdropPath, BackdropPath);
        Status = Pick(metadata.Status, Status);

        SearchText = Common.SearchText.Normalize(Title, OriginalTitle, LocalizedTitle);

        LastSyncedAtUtc = syncedAtUtc;
        if (complete)
        {
            DetailsSyncedAtUtc = syncedAtUtc;
            DetailsProvider = provider;
            SimilarSyncedAtUtc = syncedAtUtc;
            EnrichmentRequestedAtUtc = null;
        }

        string? Pick(string? incoming, string? current) =>
            complete ? Normalize(incoming) : Normalize(incoming) ?? current;
    }

    /// <summary>Asks background enrichment to fetch full details soon. Idempotent.</summary>
    public void RequestEnrichment(DateTime nowUtc) => EnrichmentRequestedAtUtc ??= nowUtc;

    /// <summary>The provider no longer returns details: keep the title and its user history, stop retrying.</summary>
    public void MarkDetailsUnavailable(DateTime nowUtc, string? provider = null)
    {
        DetailsSyncedAtUtc = nowUtc;
        DetailsProvider = provider;
        SimilarSyncedAtUtc = nowUtc;
        EnrichmentRequestedAtUtc = null;
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? Truncate(string? value, int max) => value is { Length: > 0 } && value.Length > max ? value[..max] : value;

    public void LinkExternalId(string provider, string externalId)
    {
        if (_externalIds.Any(e => e.Provider == provider && e.ExternalId == externalId))
            return;
        _externalIds.Add(new MediaExternalId(Id, provider, externalId));
    }

    /// <summary>Reconciles genres in place so unchanged rows are not deleted and re-inserted on every sync.</summary>
    public void ReplaceGenres(IEnumerable<Genre> genres)
    {
        var desired = genres.DistinctBy(g => g.Id).ToList();
        _genres.RemoveAll(existing => desired.All(g => g.Id != existing.GenreId));

        for (var position = 0; position < desired.Count; position++)
        {
            var genre = desired[position];
            var existing = _genres.FirstOrDefault(mg => mg.GenreId == genre.Id);
            if (existing is null)
                _genres.Add(new MediaGenre(this, genre, position));
            else
                existing.MoveTo(position);
        }
    }

    /// <summary>Replaces credits only when the ordered credit list actually changed.</summary>
    public void ReplaceCredits(IReadOnlyList<(Person Person, CreditRole Role, string? Character)> credits)
    {
        var unchanged = credits.Count == _credits.Count && _credits
            .OrderBy(c => c.Order)
            .Select((c, i) => c.PersonId == credits[i].Person.Id && c.Role == credits[i].Role && c.Character == credits[i].Character)
            .All(same => same);
        if (unchanged) return;

        _credits.Clear();
        for (var order = 0; order < credits.Count; order++)
        {
            var (person, role, character) = credits[order];
            _credits.Add(new MediaCredit(this, person, role, character, order));
        }
    }

    public void UpsertRating(string source, decimal value, int? voteCount, DateTime nowUtc)
    {
        if (value is < 0 or > 10)
            throw new DomainException("Ratings are normalized to a 0-10 scale.");

        var existing = _ratings.FirstOrDefault(r => r.Source == source);
        if (existing is null)
            _ratings.Add(new MediaRating(Id, source, value, voteCount, nowUtc));
        else
            existing.Update(value, voteCount, nowUtc);
    }
}
