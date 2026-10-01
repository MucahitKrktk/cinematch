using CineMatch.Domain.Interactions;

namespace CineMatch.Application.Recommendations;

/// <summary>One title the user has expressed something about, with its signed signal weight.</summary>
public sealed record TasteSignal(Guid MediaId, string Title, IReadOnlyList<string> Genres, double Weight);

/// <summary>
/// Explainable taste model: per-genre affinity in [-1, 1] derived from the user's interaction state.
/// No learning, no randomness — the same interactions always yield the same profile.
/// </summary>
public sealed class TasteProfile
{
    /// <summary>Earlier genres describe a title better than later ones.</summary>
    private static readonly double[] GenrePositionWeights = [1.0, 0.7, 0.5];
    /// <summary>
    /// Evidence threshold for confidence: opinions (like, dislike, favorite, rating) count; interest alone
    /// (watchlist 0.5, watched-only 0.25) still shapes genre affinity but never inflates confidence.
    /// </summary>
    private const double MeaningfulWeight = 0.75;
    private const double AffinitySoftness = 2.0;

    public static readonly TasteProfile Empty = new([], new Dictionary<string, double>(), 0);

    /// <summary>Genre sets of <see cref="Positive"/> (same order), built once so explanations stay O(genres) per candidate.</summary>
    private readonly HashSet<string>[] _positiveGenres;

    private TasteProfile(IReadOnlyList<TasteSignal> positive, IReadOnlyDictionary<string, double> affinity, int signalCount)
    {
        Positive = positive;
        GenreAffinity = affinity;
        SignalCount = signalCount;
        _positiveGenres = positive.Select(p => p.Genres.ToHashSet(StringComparer.Ordinal)).ToArray();
    }

    public IReadOnlyDictionary<string, double> GenreAffinity { get; }

    /// <summary>Liked or favorited titles (strongest first) — used to explain "similar to" matches.</summary>
    public IReadOnlyList<TasteSignal> Positive { get; }

    /// <summary>Number of meaningful signals (|weight| ≥ 0.75, i.e. real opinions).</summary>
    public int SignalCount { get; }

    public MatchConfidence Confidence => SignalCount switch
    {
        0 => MatchConfidence.None,
        < 5 => MatchConfidence.Low,
        < 12 => MatchConfidence.Medium,
        _ => MatchConfidence.High,
    };

    public static double PositionWeight(int position) =>
        position < GenrePositionWeights.Length ? GenrePositionWeights[position] : GenrePositionWeights[^1];

    /// <summary>
    /// The central signal weights (used by the engine and by Film DNA):
    /// favorite +2 · like +1 · dislike −1.2 · explicit rating ±1 ((r − 5.5) / 4.5) · watched without opinion +0.25 ·
    /// watchlist +0.5 (interest, weaker than a like). Skips are events only and never reach this state, so they stay neutral.
    /// </summary>
    public static double WeightOf(UserMediaInteraction state)
    {
        var weight = state.IsFavorite ? 2.0
            : state.Reaction == Reaction.Like ? 1.0
            : state.Reaction == Reaction.Dislike ? -1.2
            : 0;

        if (state.Rating is { } rating) weight += (rating - 5.5) / 4.5;
        if (weight == 0 && state.IsWatched) weight = 0.25; // watched without opinion: mild interest
        if (state.InWatchlist) weight += 0.5;
        return weight;
    }

    public static TasteProfile From(IEnumerable<TasteSignal> signals)
    {
        var list = signals.Where(s => s.Weight != 0).ToList();
        if (list.Count == 0) return Empty;

        var sums = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var signal in list)
            for (var i = 0; i < signal.Genres.Count; i++)
                sums[signal.Genres[i]] = sums.GetValueOrDefault(signal.Genres[i]) + signal.Weight * PositionWeight(i);

        var affinity = sums.ToDictionary(kv => kv.Key, kv => Math.Tanh(kv.Value / AffinitySoftness), StringComparer.Ordinal);
        var positive = list
            .Where(s => s.Weight >= 1)
            .OrderByDescending(s => s.Weight)
            .ThenBy(s => s.Title, StringComparer.Ordinal)
            .ToList();

        return new TasteProfile(positive, affinity, list.Count(s => Math.Abs(s.Weight) >= MeaningfulWeight));
    }

    public double AffinityFor(string genre) => GenreAffinity.GetValueOrDefault(genre);

    /// <summary>
    /// Title of the liked/favorited signal sharing the most genres (at least <paramref name="minOverlap"/>) with
    /// <paramref name="genres"/>; on ties the stronger one (earlier in <see cref="Positive"/>). Stops at a full overlap.
    /// </summary>
    public string? MostSimilarPositive(Guid mediaId, IReadOnlyList<string> genres, int minOverlap)
    {
        var wanted = genres.Distinct(StringComparer.Ordinal).ToArray();
        if (wanted.Length < minOverlap) return null;

        string? best = null;
        var bestOverlap = minOverlap - 1;
        for (var i = 0; i < Positive.Count; i++)
        {
            if (Positive[i].MediaId == mediaId) continue;
            var overlap = 0;
            foreach (var genre in wanted)
                if (_positiveGenres[i].Contains(genre)) overlap++;
            if (overlap <= bestOverlap) continue;
            best = Positive[i].Title;
            bestOverlap = overlap;
            if (overlap == wanted.Length) break;
        }
        return best;
    }

    /// <summary>True when none of the genres carries a real positive or negative signal yet.</summary>
    public bool IsUnexplored(IReadOnlyList<string> genres) => genres.All(g => Math.Abs(AffinityFor(g)) < 0.1);
}
