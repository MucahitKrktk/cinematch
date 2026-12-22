using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Browse;
using CineMatch.Application.Catalog;
using CineMatch.Application.Recommendations;
using CineMatch.Application.Swipe;
using CineMatch.Application.Taste;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CineMatch.Application.Tonight;

public interface ITonightService
{
    /// <summary>One primary recommendation and at most two different alternatives; guests get an impersonal decision.</summary>
    Task<TonightDecisionDto> DecideAsync(TonightRequest request, Guid? userId, CancellationToken cancellationToken);
}

/// <summary>Loads the candidates, viewer history and taste profile, lets <see cref="TonightDecision"/> decide, maps the result.</summary>
public sealed class TonightService(
    IAppDbContext db,
    IRecommendationEngine recommendationEngine,
    ITasteProfileService tasteProfiles,
    IArtworkUrlResolver artwork,
    TimeProvider timeProvider,
    IValidator<TonightRequest> validator,
    ILogger<TonightService> logger) : ITonightService
{
    /// <summary>First decision + three "Başka Bir Şey Seç" rounds; afterwards the UI offers other paths.</summary>
    public const int MaxRounds = 4;
    private const int CandidatePoolSize = 1500;
    /// <summary>Explicit ratings at or below this count as a rejection.</summary>
    private const byte PoorRating = 4;

    public async Task<TonightDecisionDto> DecideAsync(TonightRequest request, Guid? userId, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var constraints = new TonightConstraints(request.Mood, request.Type, request.Time, request.Genre, request.Era);
        var catalog = await CandidatesAsync(constraints, cancellationToken);
        var history = userId is { } id ? await HistoryAsync(id, cancellationToken) : TonightHistory.None;
        var taste = await tasteProfiles.BuildAsync(userId, cancellationToken);
        var exclude = (request.Exclude ?? []).ToHashSet();

        var outcome = TonightDecision.Decide(
            catalog, constraints, history, exclude, taste, recommendationEngine, await db.PopularityCeilingAsync(cancellationToken));

        var picks = outcome.Primary is null ? [] : new[] { outcome.Primary }.Concat(outcome.Alternatives).ToList();
        var mapped = await MapAsync(picks, constraints, history, userId is not null, cancellationToken);
        var status = outcome.Primary is not null ? TonightStatus.Decided
            : exclude.Count > 0 ? TonightStatus.Exhausted
            : TonightStatus.Empty;

        // Analytics-ready, not stored: decision requested / shown (round > 1 = reroll). No user id, only the choice.
        logger.LogInformation(
            "Tonight decision round {Round}: mood {Mood}, type {Type}, time {Time}, refined {Refined}, personalized {Personalized}, status {Status}, stage {Stage}, shown {Shown}",
            request.Round, request.Mood, request.Type, request.Time, request.Genre is not null || request.Era is not null,
            taste.Confidence != MatchConfidence.None, status, outcome.Primary?.Stage, picks.Count);

        return new TonightDecisionDto(
            status,
            mapped.FirstOrDefault(),
            mapped.Skip(1).ToList(),
            Personalized: userId is not null && taste.Confidence != MatchConfidence.None,
            userId is null ? MatchConfidence.None : taste.Confidence,
            request.Round,
            CanReroll: outcome.Primary is not null && request.Round < MaxRounds && outcome.Remaining > 0,
            await MoodGenresAsync(request.Mood, cancellationToken));
    }

    /// <summary>
    /// The type's titles within the mood's broad genre set or good enough for the quality fallback; one query.
    /// Filtering by stage happens in memory on this bounded, popularity-ordered snapshot.
    /// </summary>
    private async Task<IReadOnlyList<TonightCandidate>> CandidatesAsync(TonightConstraints constraints, CancellationToken cancellationToken)
    {
        var broad = CatalogPresets.BroadMoods[constraints.Mood];
        var source = db.Media.AsNoTracking().Where(m => !m.IsAdult && m.PosterPath != null);
        if (constraints.Type == CatalogTypeFilter.Movie) source = source.Where(m => m.Type == MediaType.Movie);
        if (constraints.Type == CatalogTypeFilter.TvShow) source = source.Where(m => m.Type == MediaType.TvShow);
        source = source.Where(m => m.Genres.Any(g => broad.Contains(g.Genre.Slug))
            || m.Ratings.Any(r => r.Value >= TonightDecision.FallbackMinRating));

        var rows = await source
            .OrderByDescending(m => m.Popularity).ThenBy(m => m.Id)
            .Take(CandidatePoolSize)
            .Select(m => new
            {
                m.Id,
                m.Type,
                m.ReleaseYear,
                m.RuntimeMinutes,
                m.Popularity,
                HasBackdrop = m.BackdropPath != null,
                Genres = m.Genres.OrderBy(g => g.Position).Select(g => new GenreRef(g.Genre.Slug, g.Genre.Name)).ToList(),
                Ratings = m.Ratings.Select(r => new RatingDto(r.Source, r.Value)).ToList(),
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new TonightCandidate(
                r.Id, r.Type, r.ReleaseYear, r.RuntimeMinutes, r.Popularity,
                MediaSummaryRow.PickPrimaryRating(r.Ratings)?.Value, r.Genres, r.HasBackdrop))
            .ToList();
    }

    private async Task<TonightHistory> HistoryAsync(Guid userId, CancellationToken cancellationToken)
    {
        var states = await db.UserMediaInteractions
            .Where(i => i.UserId == userId)
            .Select(i => new { i.MediaId, i.IsWatched, i.InWatchlist, i.Reaction, i.Rating })
            .ToListAsync(cancellationToken);
        var skips = await db.InteractionEvents
            .Where(e => e.UserId == userId && e.Type == InteractionType.Skipped)
            .GroupBy(e => e.MediaId)
            .Select(g => new { MediaId = g.Key, Count = g.Count(), Last = g.Max(e => e.OccurredAtUtc) })
            .ToListAsync(cancellationToken);

        var cooldownStart = timeProvider.GetUtcNow().UtcDateTime - SwipeService.SkipCooldown;
        var blocked = states
            .Where(s => s.Reaction == Reaction.Dislike || s.Rating <= PoorRating)
            .Select(s => s.MediaId)
            .Concat(skips.Where(s => s.Count >= SwipeService.PermanentSkipCount).Select(s => s.MediaId))
            .ToHashSet();

        return new TonightHistory(
            blocked,
            states.Where(s => s.IsWatched || s.Reaction == Reaction.Like || s.Rating is not null).Select(s => s.MediaId).ToHashSet(),
            skips.Where(s => s.Last >= cooldownStart).Select(s => s.MediaId).ToHashSet(),
            states.Where(s => s.InWatchlist).Select(s => s.MediaId).ToHashSet());
    }

    private async Task<List<TonightPickDto>> MapAsync(
        IReadOnlyList<TonightPick> picks, TonightConstraints constraints, TonightHistory history, bool signedIn, CancellationToken cancellationToken)
    {
        if (picks.Count == 0) return [];

        var ids = picks.Select(p => p.Candidate.Id).ToList();
        var rows = await db.Media.AsNoTracking().Where(m => ids.Contains(m.Id)).SelectSummaryRows().ToDictionaryAsync(r => r.Id, cancellationToken);
        var overviews = await db.Media.AsNoTracking().Where(m => ids.Contains(m.Id))
            .Select(m => new { m.Id, m.Overview })
            .ToDictionaryAsync(m => m.Id, m => m.Overview, cancellationToken);
        var moodSlugs = CatalogPresets.Moods[constraints.Mood];

        return picks.Where(p => rows.ContainsKey(p.Candidate.Id)).Select(p =>
        {
            var c = p.Candidate;
            var limit = TonightDecision.LimitFor(c.Type, constraints.Time);
            var inWatchlist = history.Watchlist.Contains(c.Id);
            var personal = p.Match.Reason.Kind is ReasonKind.TasteMatch or ReasonKind.BecauseYouLiked;
            var reason = new TonightReasonDto(
                // Tonight's sentence has its own wording for a liked title (SimilarTitle), so both kinds read as a taste match.
                personal ? ReasonKind.TasteMatch : p.Match.Reason.Kind,
                personal ? p.Match.Reason.Genres : [],
                p.Match.Reason.SimilarTitle,
                c.Genres.Where(g => moodSlugs.Contains(g.Slug)).Select(g => g.Name).Take(2).ToList(),
                c.RuntimeMinutes,
                limit,
                FitsTime: limit is { } l && c.RuntimeMinutes <= l,
                inWatchlist);
            return new TonightPickDto(
                rows[c.Id].ToDto(artwork), overviews.GetValueOrDefault(c.Id),
                signedIn ? p.Match.MatchPercent : null, reason, p.Relaxed, inWatchlist);
        }).ToList();
    }

    /// <summary>Options for the optional genre refinement, in the mood's own order.</summary>
    private async Task<IReadOnlyList<GenreRef>> MoodGenresAsync(string mood, CancellationToken cancellationToken)
    {
        var slugs = CatalogPresets.Moods[mood];
        var genres = await db.Genres.Where(g => slugs.Contains(g.Slug)).Select(g => new GenreRef(g.Slug, g.Name)).ToListAsync(cancellationToken);
        return genres.OrderBy(g => Array.IndexOf(slugs, g.Slug)).ToList();
    }
}
