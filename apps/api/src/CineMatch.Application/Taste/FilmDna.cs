using CineMatch.Application.Recommendations;
using CineMatch.Domain.Catalog;

namespace CineMatch.Application.Taste;

public enum TasteStage
{
    /// <summary>"Yeni başlıyor": too few signals to say anything.</summary>
    Starting = 0,
    /// <summary>"Şekilleniyor".</summary>
    Forming = 1,
    /// <summary>"Güçlü profil": enough signals across several genres.</summary>
    Strong = 2,
}

public sealed record GenreShare(string Slug, string Name, double Share, double Affinity);

public sealed record BucketShare(string Key, int? From, int? To, double Share);

public sealed record TypeShare(double Movie, double TvShow);

public sealed record RatingTendency(int RatedCount, double AverageRating, double? AverageCommunityRating);

public sealed record FilmDnaResult(
    TasteStage Stage,
    int SignalCount,
    int PositiveCount,
    IReadOnlyList<GenreShare> TopGenres,
    IReadOnlyList<GenreShare> LessPreferred,
    IReadOnlyList<BucketShare>? Eras,
    IReadOnlyList<BucketShare>? Runtimes,
    TypeShare? Types,
    RatingTendency? Ratings,
    IReadOnlyList<Guid> Representative);

/// <summary>
/// User-facing taste dimensions from real interactions only. Pure and deterministic.
/// Genre strength reuses <see cref="TasteProfile"/> (the engine's own interpretation), so the profile and
/// recommendations agree on the strongest preferences. Dislikes subtract from every dimension; a dimension
/// is omitted (null) when there is not enough data to be meaningful.
/// </summary>
public static class FilmDna
{
    public const int MinSignalsForDimensions = 5;
    public const int MinRuntimeSamples = 5;
    public const int MinRatings = 3;
    public const int StrongMinSignals = 12;
    public const int StrongMinGenres = 3;
    private const double TopGenreAffinity = 0.2;
    private const double LessPreferredAffinity = -0.25;
    private const int MaxTopGenres = 6;
    private const int MaxRepresentative = 6;

    public static readonly (string Key, int? From, int? To)[] EraBuckets =
        [("pre-1980", null, 1979), ("1980-1999", 1980, 1999), ("2000-2009", 2000, 2009), ("2010-2019", 2010, 2019), ("2020", 2020, null)];

    public static readonly (string Key, int? From, int? To)[] RuntimeBuckets =
        [("short", null, 89), ("standard", 90, 119), ("long", 120, 149), ("epic", 150, null)];

    public static FilmDnaResult Calculate(IReadOnlyList<TasteInput> unordered)
    {
        // A fixed order makes floating-point sums (and so every share) independent of how inputs arrive.
        var inputs = unordered.OrderBy(i => i.MediaId).ToList();
        var taste = TasteProfileService.ToProfile(inputs);
        var positive = inputs.Where(i => i.Weight > 0).ToList();

        var genres = GenreShares(inputs, taste);
        var topGenres = genres.Where(g => g.Affinity >= TopGenreAffinity && g.Share > 0).Take(MaxTopGenres).ToList();
        var lessPreferred = genres.Where(g => g.Affinity <= LessPreferredAffinity).OrderBy(g => g.Affinity).ThenBy(g => g.Slug, StringComparer.Ordinal).Take(3).ToList();

        var enough = positive.Count >= MinSignalsForDimensions;
        var stage = taste.SignalCount < MinSignalsForDimensions ? TasteStage.Starting
            : taste.SignalCount >= StrongMinSignals && topGenres.Count >= StrongMinGenres ? TasteStage.Strong
            : TasteStage.Forming;

        var movieRuntimes = inputs.Where(i => i.Type == MediaType.Movie && i.RuntimeMinutes is > 0).ToList();
        var rated = inputs.Where(i => i.Rating is not null).ToList();

        return new FilmDnaResult(
            stage,
            taste.SignalCount,
            positive.Count,
            stage == TasteStage.Starting ? [] : topGenres,
            stage == TasteStage.Starting ? [] : lessPreferred,
            enough ? Buckets(inputs.Where(i => i.Year is not null), i => i.Year!.Value, EraBuckets) : null,
            movieRuntimes.Count(i => i.Weight > 0) >= MinRuntimeSamples ? Buckets(movieRuntimes, i => i.RuntimeMinutes!.Value, RuntimeBuckets) : null,
            enough ? Types(inputs) : null,
            rated.Count >= MinRatings
                ? new RatingTendency(rated.Count, rated.Average(i => (double)i.Rating!.Value),
                    rated.Any(i => i.CommunityRating is not null) ? rated.Where(i => i.CommunityRating is not null).Average(i => (double)i.CommunityRating!.Value) : null)
                : null,
            positive
                .Where(i => i.Weight >= 1)
                .OrderByDescending(i => i.Weight).ThenByDescending(i => i.LastActivityUtc).ThenBy(i => i.MediaId)
                .Take(MaxRepresentative)
                .Select(i => i.MediaId)
                .ToList());
    }

    /// <summary>Net (likes minus dislikes) position-weighted genre strength; share of the positive total.</summary>
    private static List<GenreShare> GenreShares(IReadOnlyList<TasteInput> inputs, TasteProfile taste)
    {
        var sums = new Dictionary<string, (GenreRef Genre, double Sum)>(StringComparer.Ordinal);
        foreach (var input in inputs)
            for (var i = 0; i < input.Genres.Count; i++)
            {
                var genre = input.Genres[i];
                var current = sums.GetValueOrDefault(genre.Slug, (genre, 0));
                sums[genre.Slug] = (genre, current.Sum + input.Weight * TasteProfile.PositionWeight(i));
            }

        var total = sums.Values.Sum(v => Math.Max(0, v.Sum));
        return sums.Values
            .Select(v => new GenreShare(v.Genre.Slug, v.Genre.Name, Round(total > 0 ? Math.Max(0, v.Sum) / total : 0), Round(taste.AffinityFor(v.Genre.Name))))
            .OrderByDescending(g => g.Affinity).ThenByDescending(g => g.Share).ThenBy(g => g.Slug, StringComparer.Ordinal)
            .ToList();
    }

    private static IReadOnlyList<BucketShare> Buckets(IEnumerable<TasteInput> inputs, Func<TasteInput, int> value, (string Key, int? From, int? To)[] buckets)
    {
        var sums = buckets.ToDictionary(b => b.Key, _ => 0.0);
        foreach (var input in inputs)
        {
            var v = value(input);
            var bucket = buckets.First(b => (b.From is null || v >= b.From) && (b.To is null || v <= b.To));
            sums[bucket.Key] += input.Weight;
        }
        var total = sums.Values.Sum(s => Math.Max(0, s));
        return buckets.Select(b => new BucketShare(b.Key, b.From, b.To, Round(total > 0 ? Math.Max(0, sums[b.Key]) / total : 0))).ToList();
    }

    /// <summary>Shares are presented, not computed on further; 4 decimals avoid fake precision in the API.</summary>
    private static double Round(double value) => Math.Round(value, 4);

    private static TypeShare Types(IReadOnlyList<TasteInput> inputs)
    {
        var movie = Math.Max(0, inputs.Where(i => i.Type == MediaType.Movie).Sum(i => i.Weight));
        var tv = Math.Max(0, inputs.Where(i => i.Type == MediaType.TvShow).Sum(i => i.Weight));
        var total = movie + tv;
        return total > 0 ? new TypeShare(Round(movie / total), Round(tv / total)) : new TypeShare(0, 0);
    }
}
