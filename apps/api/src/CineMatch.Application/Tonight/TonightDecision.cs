using CineMatch.Application.Browse;
using CineMatch.Application.Recommendations;
using CineMatch.Application.Taste;
using CineMatch.Domain.Catalog;

namespace CineMatch.Application.Tonight;

/// <summary>Genres in provider order (most representative first); rating = the primary source used everywhere.</summary>
public sealed record TonightCandidate(
    Guid Id, MediaType Type, int? Year, int? RuntimeMinutes, double Popularity, decimal? Rating, IReadOnlyList<GenreRef> Genres, bool HasBackdrop);

/// <summary>What the viewer already expressed; <see cref="None"/> for guests.</summary>
/// <param name="Blocked">Never suggested: disliked, poorly rated, favorites, repeatedly skipped.</param>
/// <param name="Seen">Watched, liked or rated: suggested again only as a disclosed fallback.</param>
public sealed record TonightHistory(
    IReadOnlySet<Guid> Blocked, IReadOnlySet<Guid> Seen, IReadOnlySet<Guid> RecentlySkipped, IReadOnlySet<Guid> Watchlist)
{
    public static readonly TonightHistory None = new(new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>());
}

public sealed record TonightConstraints(string Mood, CatalogTypeFilter Type, TonightTime Time, string? Genre = null, string? Era = null);

/// <param name="Score">Decision score: engine score plus the decision adjustments below.</param>
/// <param name="Stage">First fallback stage that admits the title (1 = exact).</param>
public sealed record TonightPick(
    TonightCandidate Candidate, ScoredRecommendation Match, double Score, int Stage, IReadOnlyList<TonightRelaxation> Relaxed);

/// <param name="Remaining">Fitting titles not shown yet (after this decision).</param>
public sealed record TonightOutcome(TonightPick? Primary, IReadOnlyList<TonightPick> Alternatives, int Remaining);

/// <summary>
/// "Bu akşam ne izlesem?" — one decision from a few constraints. Pure and deterministic: the same catalog snapshot,
/// history and constraints always give the same answer (ties break by id; no randomness).
/// <list type="number">
/// <item>Hard rules (never relaxed): media type, blocked titles, titles already shown in this session.</item>
/// <item>Every other title gets the first fallback stage that admits it: exact → recently skipped allowed → runtime
/// stretched a little → already seen → optional refinement loosened → mood broadened → high-quality fallback.</item>
/// <item>The pool is the smallest stage prefix holding a primary and two alternatives.</item>
/// <item>Scoring reuses <see cref="IRecommendationEngine"/> (quality/popularity prior blended with taste by profile
/// confidence) and adds mood fit, a small watchlist boost and a penalty per loosened choice.</item>
/// <item>Primary = lowest stage, then best score. Alternatives trade score against similarity to what is already chosen.</item>
/// </list>
/// </summary>
public static class TonightDecision
{
    public const int Exact = 1;
    public const int SoftPreferences = 2;
    public const int RuntimeStretched = 3;
    public const int Rewatch = 4;
    public const int RefinementRelaxed = 5;
    public const int MoodBroadened = 6;
    public const int QualityFallback = 7;

    public const int MaxAlternatives = 2;
    private const int MinPoolSize = 1 + MaxAlternatives;

    public const int RuntimeStretchMinutes = 15;
    public const int EraStretchYears = 10;
    public const decimal FallbackMinRating = 7.0m;

    private const double MoodFitBonus = 0.08;
    private const double WatchlistBoost = 0.05;
    private const double RecentSkipPenalty = 0.05;
    private const double NoBackdropPenalty = 0.03;
    private const double DiversityWeight = 0.35;
    /// <summary>Alternatives stay within this distance of the primary's score when the pool allows it.</summary>
    private const double AlternativeScoreFloor = 0.3;

    private static readonly IReadOnlyDictionary<TonightRelaxation, double> RelaxationPenalty = new Dictionary<TonightRelaxation, double>
    {
        [TonightRelaxation.Runtime] = 0.06,
        [TonightRelaxation.Rewatch] = 0.15,
        [TonightRelaxation.Genre] = 0.06,
        [TonightRelaxation.Era] = 0.05,
        [TonightRelaxation.Mood] = 0.10,
    };

    /// <summary>Movie runtime or TV episode length limit for the chosen time.</summary>
    public static int? LimitFor(MediaType type, TonightTime time) => (type, time) switch
    {
        (MediaType.Movie, TonightTime.Short) => 90,
        (MediaType.Movie, TonightTime.Medium) => 120,
        (MediaType.TvShow, TonightTime.Short) => 30,
        (MediaType.TvShow, TonightTime.Medium) => 60,
        _ => null,
    };

    public static TonightOutcome Decide(
        IReadOnlyCollection<TonightCandidate> catalog,
        TonightConstraints constraints,
        TonightHistory history,
        IReadOnlySet<Guid> shown,
        TasteProfile taste,
        IRecommendationEngine engine,
        double popularityCeiling)
    {
        var admitted = catalog
            .Where(c => TypeMatches(c.Type, constraints.Type) && !history.Blocked.Contains(c.Id) && !shown.Contains(c.Id))
            .Select(c => (Candidate: c, Admission: Admit(c, constraints, history)))
            .Where(x => x.Admission is not null)
            .Select(x => (x.Candidate, x.Admission!.Value.Stage, x.Admission.Value.Relaxed))
            .ToList();
        if (admitted.Count == 0) return new TonightOutcome(null, [], 0);

        var stages = admitted.Select(a => a.Stage).Distinct().Order().ToList();
        var cutoff = stages.FirstOrDefault(s => admitted.Count(a => a.Stage <= s) >= MinPoolSize, stages[^1]);
        var pool = admitted.Where(a => a.Stage <= cutoff).ToDictionary(a => a.Candidate.Id);

        var moodGenres = CatalogPresets.Moods[constraints.Mood];
        var picks = engine
            .Rank(pool.Values.Select(a => new RecommendationCandidate(
                a.Candidate.Id, a.Candidate.Rating, a.Candidate.Popularity, a.Candidate.Genres.Select(g => g.Name).ToList())).ToList(),
                taste, popularityCeiling)
            .Select(match =>
            {
                var (candidate, stage, relaxed) = pool[match.MediaId];
                var score = match.Score
                    + MoodFitBonus * MoodFit(candidate.Genres, moodGenres)
                    + (history.Watchlist.Contains(candidate.Id) ? WatchlistBoost : 0)
                    - (history.RecentlySkipped.Contains(candidate.Id) ? RecentSkipPenalty : 0)
                    - (candidate.HasBackdrop ? 0 : NoBackdropPenalty)
                    - relaxed.Sum(r => RelaxationPenalty[r]);
                return new TonightPick(candidate, match, score, stage, relaxed);
            })
            .ToList();

        var primary = picks.OrderBy(p => p.Stage).ThenByDescending(p => p.Score).ThenBy(p => p.Candidate.Id).First();
        var alternatives = Alternatives(primary, picks);
        return new TonightOutcome(primary, alternatives, admitted.Count - 1 - alternatives.Count);
    }

    private static bool TypeMatches(MediaType type, CatalogTypeFilter filter) => filter switch
    {
        CatalogTypeFilter.Movie => type == MediaType.Movie,
        CatalogTypeFilter.TvShow => type == MediaType.TvShow,
        _ => true,
    };

    /// <summary>First stage admitting the title and the explicit choices it loosens; null = not even the fallback fits.</summary>
    private static (int Stage, List<TonightRelaxation> Relaxed)? Admit(TonightCandidate c, TonightConstraints constraints, TonightHistory history)
    {
        var stage = history.RecentlySkipped.Contains(c.Id) ? SoftPreferences : Exact;
        var relaxed = new List<TonightRelaxation>();
        var onlyAsFallback = false;
        var slugs = c.Genres.Select(g => g.Slug).ToList();

        if (LimitFor(c.Type, constraints.Time) is { } limit && !(c.RuntimeMinutes is { } runtime && runtime <= limit))
        {
            relaxed.Add(TonightRelaxation.Runtime);
            if (c.RuntimeMinutes is null || c.RuntimeMinutes <= limit + RuntimeStretchMinutes) stage = Math.Max(stage, RuntimeStretched);
            else onlyAsFallback = true;
        }

        if (history.Seen.Contains(c.Id))
        {
            relaxed.Add(TonightRelaxation.Rewatch);
            stage = Math.Max(stage, Rewatch);
        }

        if (constraints.Genre is { } genre && !slugs.Contains(genre))
        {
            relaxed.Add(TonightRelaxation.Genre);
            stage = Math.Max(stage, RefinementRelaxed);
        }

        if (constraints.Era is { } eraKey && FilmDna.EraBuckets.FirstOrDefault(b => b.Key == eraKey) is { Key: not null } era
            && !InRange(c.Year, era.From, era.To, 0))
        {
            relaxed.Add(TonightRelaxation.Era);
            if (InRange(c.Year, era.From, era.To, EraStretchYears)) stage = Math.Max(stage, RefinementRelaxed);
            else onlyAsFallback = true;
        }

        if (!slugs.Any(CatalogPresets.Moods[constraints.Mood].Contains))
        {
            relaxed.Add(TonightRelaxation.Mood);
            if (slugs.Any(CatalogPresets.BroadMoods[constraints.Mood].Contains)) stage = Math.Max(stage, MoodBroadened);
            else onlyAsFallback = true;
        }

        if (!onlyAsFallback) return (stage, relaxed);
        return c.Rating >= FallbackMinRating ? (QualityFallback, relaxed) : null;
    }

    private static bool InRange(int? year, int? from, int? to, int stretch) =>
        year is { } y && (from is null || y >= from - stretch) && (to is null || y <= to + stretch);

    /// <summary>Position-weighted share of the title's genres that belong to the mood, in [0, 1].</summary>
    private static double MoodFit(IReadOnlyList<GenreRef> genres, IReadOnlyCollection<string> moodGenres)
    {
        if (genres.Count == 0) return 0;
        double hit = 0, total = 0;
        for (var i = 0; i < genres.Count; i++)
        {
            var w = TasteProfile.PositionWeight(i);
            total += w;
            if (moodGenres.Contains(genres[i].Slug)) hit += w;
        }
        return hit / total;
    }

    /// <summary>Greedy diversification: good score, but meaningfully different from everything already chosen.</summary>
    private static IReadOnlyList<TonightPick> Alternatives(TonightPick primary, IReadOnlyList<TonightPick> picks)
    {
        var rest = picks.Where(p => p != primary).ToList();
        var near = rest.Where(p => p.Score >= primary.Score - AlternativeScoreFloor).ToList();
        if (near.Count >= MaxAlternatives) rest = near;

        var chosen = new List<TonightPick> { primary };
        while (chosen.Count <= MaxAlternatives && rest.Count > 0)
        {
            var next = rest
                .OrderByDescending(p => p.Score - DiversityWeight * chosen.Max(c => Similarity(p.Candidate, c.Candidate)))
                .ThenBy(p => p.Candidate.Id)
                .First();
            chosen.Add(next);
            rest.Remove(next);
        }
        return chosen.Skip(1).ToList();
    }

    /// <summary>Genre overlap, same leading genre and same type — in [0, 1].</summary>
    public static double Similarity(TonightCandidate a, TonightCandidate b)
    {
        var sa = a.Genres.Select(g => g.Slug).ToHashSet(StringComparer.Ordinal);
        var sb = b.Genres.Select(g => g.Slug).ToHashSet(StringComparer.Ordinal);
        var union = sa.Union(sb).Count();
        var jaccard = union == 0 ? 0 : (double)sa.Intersect(sb).Count() / union;
        var samePrimary = a.Genres.Count > 0 && b.Genres.Count > 0 && a.Genres[0].Slug == b.Genres[0].Slug;
        return 0.5 * jaccard + 0.3 * (samePrimary ? 1 : 0) + 0.2 * (a.Type == b.Type ? 1 : 0);
    }
}
