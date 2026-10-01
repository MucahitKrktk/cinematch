using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Application.Catalog;
using CineMatch.Application.Common.Exceptions;
using CineMatch.Application.Home;
using CineMatch.Application.Interactions;
using CineMatch.Application.Recommendations;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CineMatch.Application.Details;

public interface IMediaDetailService
{
    Task<MediaDetailDto> GetAsync(Guid mediaId, Guid? userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<RecommendedMediaDto>> GetSimilarAsync(Guid mediaId, Guid? userId, int limit, CancellationToken cancellationToken);
    Task<AvailabilityDto> GetAvailabilityAsync(Guid mediaId, string countryCode, CancellationToken cancellationToken);
}

public sealed class MediaDetailService(
    IAppDbContext db,
    IRecommendationEngine recommendationEngine,
    ITasteProfileService tasteProfiles,
    ICatalogSyncService catalogSync,
    ICatalogEnrichmentRequests enrichmentRequests,
    IEnumerable<IStreamingProvider> streamingProviders,
    IArtworkUrlResolver artwork,
    TimeProvider timeProvider,
    ILogger<MediaDetailService> logger,
    IOperationalSignals? signals = null) : IMediaDetailService
{
    public const int MaxCast = 16;
    public const int MaxSimilar = 20;
    private const int CandidatePoolSize = 500;
    private static readonly TimeSpan DetailsMaxAge = TimeSpan.FromDays(30);
    private static readonly string[] PublicExternalIdProviders = ["tmdb", "imdb"];

    public async Task<MediaDetailDto> GetAsync(Guid mediaId, Guid? userId, CancellationToken cancellationToken)
    {
        var sync = await db.Media
            .Where(m => m.Id == mediaId && !m.IsAdult)
            .Select(m => new { m.DetailsSyncedAtUtc })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Media", mediaId);

        // Never enriched: a short, failure-safe fetch so the page can show runtime/credits on first view.
        // Stale: just flag it — the stored data is good enough and the worker refreshes it.
        if (sync.DetailsSyncedAtUtc is null)
            await catalogSync.TryEnrichNowAsync(mediaId, cancellationToken);
        else if (sync.DetailsSyncedAtUtc < timeProvider.GetUtcNow().UtcDateTime - DetailsMaxAge)
            await enrichmentRequests.RequestAsync(mediaId, cancellationToken);

        var media = await db.Media
            .AsNoTracking()
            .Include(m => m.Genres).ThenInclude(g => g.Genre)
            .Include(m => m.Ratings)
            .Include(m => m.ExternalIds)
            .Include(m => m.Credits).ThenInclude(c => c.Person)
            .FirstAsync(m => m.Id == mediaId, cancellationToken);

        var genres = media.Genres.OrderBy(g => g.Position).Select(g => g.Genre.Name).ToList();
        var ratings = media.Ratings.Select(r => new RatingDto(r.Source, r.Value)).ToList();
        var primary = MediaSummaryRow.PickPrimaryRating(ratings);

        var taste = await tasteProfiles.BuildAsync(userId, cancellationToken);
        var score = recommendationEngine.Rank(
            [new RecommendationCandidate(media.Id, primary?.Value, media.Popularity, genres)],
            taste,
            await db.PopularityCeilingAsync(cancellationToken)).Single();

        InteractionStateDto? state = null;
        if (userId is { } id)
        {
            var interaction = await db.UserMediaInteractions.AsNoTracking()
                .FirstOrDefaultAsync(i => i.UserId == id && i.MediaId == mediaId, cancellationToken);
            state = interaction is null
                ? new InteractionStateDto(mediaId, false, false, false, Reaction.None, null)
                : InteractionStateDto.From(interaction);
        }

        return new MediaDetailDto(
            media.Id,
            media.Type,
            media.Title,
            media.OriginalTitle is { } original && original != media.Title ? original : null,
            media.Overview,
            media.Tagline,
            media.ReleaseYear,
            media.ReleaseDate,
            media.RuntimeMinutes,
            genres,
            media.OriginCountries,
            media.OriginalLanguage,
            media.Status,
            artwork.Poster(media.PosterPath, ArtworkSize.Large),
            artwork.Poster(media.PosterPath, ArtworkSize.Small),
            artwork.Backdrop(media.BackdropPath, ArtworkSize.Large),
            artwork.Backdrop(media.BackdropPath, ArtworkSize.Small),
            primary,
            primary is null ? null : media.Ratings.First(r => r.Source == primary.Source).VoteCount,
            Credits(media),
            media.ExternalIds
                .Where(e => PublicExternalIdProviders.Contains(e.Provider))
                .OrderBy(e => e.Provider)
                .Select(e => new ExternalIdDto(e.Provider, e.ExternalId))
                .ToList(),
            new MatchDto(score.MatchPercent, score.Confidence, score.Reason),
            state,
            media.DetailsSyncedAtUtc is not null);
    }

    /// <summary>Makers first (director/creator, then writers), then the top-billed cast.</summary>
    private IReadOnlyList<CreditDto> Credits(Media media)
    {
        static int RoleRank(CreditRole role) => role switch
        {
            CreditRole.Director or CreditRole.Creator => 0,
            CreditRole.Writer => 1,
            CreditRole.Cast => 2,
            _ => 3,
        };

        var makers = media.Credits.Where(c => c.Role != CreditRole.Cast);
        var cast = media.Credits.Where(c => c.Role == CreditRole.Cast).OrderBy(c => c.Order).Take(MaxCast);
        return makers.Concat(cast)
            .OrderBy(c => RoleRank(c.Role))
            .ThenBy(c => c.Order)
            .Select(c => new CreditDto(c.PersonId, c.Person.Name, c.Role, c.Character, artwork.Profile(c.Person.ProfileImageUrl, ArtworkSize.Small)))
            .ToList();
    }

    public async Task<IReadOnlyList<RecommendedMediaDto>> GetSimilarAsync(Guid mediaId, Guid? userId, int limit, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, MaxSimilar);
        var source = await db.Media
            .Where(m => m.Id == mediaId)
            .Select(m => new { m.Type, Genres = m.Genres.OrderBy(g => g.Position).Select(g => g.Genre.Name).ToList() })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Media", mediaId);

        // Titles the user already watched or disliked are not useful suggestions.
        var excluded = userId is { } id
            ? (await db.UserMediaInteractions
                .Where(i => i.UserId == id && (i.IsWatched || i.Reaction == Reaction.Dislike))
                .Select(i => i.MediaId)
                .ToListAsync(cancellationToken)).ToHashSet()
            : [];
        excluded.Add(mediaId);

        var pool = await db.Media
            .AsNoTracking()
            .Where(m => !m.IsAdult)
            .OrderByDescending(m => m.Popularity)
            .Take(CandidatePoolSize)
            .SelectSummaryRows()
            .ToListAsync(cancellationToken);
        var rows = pool.Where(r => !excluded.Contains(r.Id)).ToDictionary(r => r.Id);

        var taste = await tasteProfiles.BuildAsync(userId, cancellationToken);
        var ranked = recommendationEngine.Rank(
            rows.Values.Select(r => new RecommendationCandidate(r.Id, r.PrimaryRating?.Value, r.Popularity, r.Genres)).ToList(),
            taste,
            await db.PopularityCeilingAsync(cancellationToken));

        return SimilarTitles
            .Select(source.Genres, ranked.Select(s => new SimilarTitles.Candidate(s, rows[s.MediaId].Genres, rows[s.MediaId].Type == source.Type)), limit)
            .Select(s => new RecommendedMediaDto(rows[s.MediaId].ToDto(artwork), s.MatchPercent))
            .ToList();
    }

    /// <summary>Only Türkiye is offered for now; anything else is answered as Türkiye (and says so), which also bounds provider cache keys.</summary>
    public const string AvailabilityCountry = "TR";

    public async Task<AvailabilityDto> GetAvailabilityAsync(Guid mediaId, string countryCode, CancellationToken cancellationToken)
    {
        var country = AvailabilityCountry;
        var references = await db.Media
            .Where(m => m.Id == mediaId && !m.IsAdult)
            .Select(m => m.ExternalIds.Select(e => new { e.Provider, e.ExternalId }).ToList())
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Media", mediaId);

        var provider = streamingProviders.FirstOrDefault();
        if (provider is null) return new AvailabilityDto(AvailabilityStatus.NotConfigured, country, []);

        try
        {
            var availability = await provider.GetAvailabilityAsync(references.Select(r => new ExternalMediaRef(r.Provider, r.ExternalId)).ToList(), country, cancellationToken);
            return availability.Offers.Count == 0
                ? new AvailabilityDto(AvailabilityStatus.NoOffers, country, [], availability.InfoUrl)
                : new AvailabilityDto(AvailabilityStatus.Available, country,
                    availability.Offers.Select(o => new StreamingOfferDto(o.Service, o.Type.ToString(), o.Url, o.LogoUrl)).ToList(), availability.InfoUrl);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Unknown is not the same as "nowhere": say so, and never leak the provider's error text.
            signals?.Record(OperationalSignal.ProviderFailure);
            logger.LogWarning("Streaming availability for {MediaId} failed: {ErrorType}", mediaId, ex.GetType().Name);
            return new AvailabilityDto(AvailabilityStatus.Unavailable, country, []);
        }
    }
}
