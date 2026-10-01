using CineMatch.Domain.Catalog;

namespace CineMatch.Evaluation.Data;

/// <summary>
/// Deterministic 12K catalog + users with latent tastes (seeded; identical on every machine and run).
/// <para>
/// The latent model is frozen with the V1 baseline (Phase 13A) and must not be tuned for any engine. A user's utility for
/// a title is <c>genre fit + favourite director (1.0) + era fit (≤ 0.35) + type preference (±0.25) + quality (0.35 per
/// rating point) + noise (σ 0.3)</c>; genre fit is the position-weighted mean of the user's genre weights (1 / 0.7 / 0.5).
/// Outcomes: ≥ 1.15 favourite (30 %) or like · ≥ 0.55 like · ≥ 0.2 watched (60 %) or watchlist · ≥ −0.2 skip · else dislike.
/// Titles reach a user through popularity (45 %), a liked genre (40 %), a favourite director (7 %) or the long tail (8 %).
/// </para>
/// Real tastes have director, era and type components that V1 does not model: the headroom is part of the ground truth,
/// which is why V2 must also hold up on the real-data copy and the persona suite.
/// </summary>
public static class SyntheticDataset
{
    public const int DefaultSeed = 20260925;
    public static readonly DateTime Epoch = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Genre names as stored (Turkish) with their share as a primary genre.</summary>
    public static readonly (string Name, double Share)[] Genres =
    [
        ("Dram", 0.20), ("Komedi", 0.12), ("Aksiyon", 0.10), ("Animasyon", 0.07), ("Suç", 0.06), ("Gerilim", 0.06),
        ("Korku", 0.05), ("Bilim Kurgu", 0.05), ("Macera", 0.05), ("Romantik", 0.05), ("Belgesel", 0.03), ("Gizem", 0.03),
        ("Fantastik", 0.03), ("Aile", 0.03), ("Tarih", 0.02), ("Savaş", 0.02), ("Müzik", 0.01), ("Western", 0.01), ("TV Filmi", 0.01),
    ];

    private static readonly (string Code, double Share)[] Languages =
        [("en", 0.60), ("tr", 0.10), ("ko", 0.08), ("ja", 0.08), ("fr", 0.05), ("es", 0.05), ("de", 0.04)];

    public sealed record Director(Guid Id, string StyleGenre, List<Guid> Titles);

    public sealed record Catalog(IReadOnlyList<EvalMedia> Media, IReadOnlyList<Director> Directors);

    /// <summary>The catalog alone (personas build on it).</summary>
    public static Catalog BuildCatalog(int mediaCount = 12_000, int seed = DefaultSeed)
    {
        var rng = new Random(seed);
        var directors = new List<Director>();
        var actors = Enumerable.Range(0, 6_000).Select(i => Id("actor", i)).ToArray();
        var actorWeights = Enumerable.Range(1, actors.Length).Select(r => 1.0 / Math.Pow(r, 0.9)).ToArray();
        var actorPick = new WeightedPicker(actorWeights);
        var primaryPick = new WeightedPicker(Genres.Select(g => g.Share).ToArray());
        // Drama is the most common companion genre, as in the real catalog.
        var secondaryWeights = Genres.Select(g => g.Name == "Dram" ? 0.30 : g.Share).ToArray();
        var secondaryPick = new WeightedPicker(secondaryWeights);
        var languagePick = new WeightedPicker(Languages.Select(l => l.Share).ToArray());

        var media = new List<EvalMedia>(mediaCount);
        Director? current = null;
        var remainingInCareer = 0;
        for (var i = 0; i < mediaCount; i++)
        {
            if (remainingInCareer == 0)
            {
                // Heavy-tailed careers: most directors have 1–3 titles, a few more than 15.
                remainingInCareer = Math.Min(25, 1 + (int)Math.Floor(Math.Pow(rng.NextDouble(), -0.55) - 1));
                current = new Director(Id("director", directors.Count), Genres[primaryPick.Pick(rng)].Name, []);
                directors.Add(current);
            }
            remainingInCareer--;

            var type = rng.NextDouble() < 0.7 ? MediaType.Movie : MediaType.TvShow;
            var primary = rng.NextDouble() < 0.6 ? current!.StyleGenre : Genres[primaryPick.Pick(rng)].Name;
            var genres = new List<string> { primary };
            var extra = rng.NextDouble() switch { < 0.18 => 0, < 0.55 => 1, < 0.88 => 2, _ => 3 };
            for (var k = 0; k < extra; k++)
            {
                var g = Genres[secondaryPick.Pick(rng)].Name;
                if (!genres.Contains(g)) genres.Add(g);
            }

            var logPop = Normal(rng, 3.2, 1.2);
            var z = (logPop - 3.2) / 1.2;
            decimal? rating = rng.NextDouble() < 0.05 ? null : (decimal)Math.Round(Math.Clamp(Normal(rng, 6.5, 0.8) + 0.15 * z, 3.0, 9.2), 1);
            var year = Math.Max(1950, 2026 - (int)Math.Floor(Math.Abs(Normal(rng, 0, 15))));
            var runtime = type == MediaType.Movie ? (int)Math.Round(Math.Clamp(Normal(rng, 110, 20), 70, 200)) : (int)Math.Round(Math.Clamp(Normal(rng, 45, 12), 20, 70));
            var cast = new List<Guid>();
            while (cast.Count < 5)
            {
                var a = actors[actorPick.Pick(rng)];
                if (!cast.Contains(a)) cast.Add(a);
            }

            var id = Id("media", i);
            current!.Titles.Add(id);
            media.Add(new EvalMedia(id, $"Synthetic {i}", type, year, runtime, Languages[languagePick.Pick(rng)].Code,
                Math.Round(Math.Exp(logPop), 3), rating, genres, [current.Id], cast, HasPoster: rng.NextDouble() < 0.97));
        }
        return new Catalog(media, directors);
    }

    /// <summary>Latent taste of a synthetic user (kept for diagnostics; recommenders never see it).</summary>
    public sealed record Taste(Dictionary<string, double> GenreWeights, HashSet<Guid> FavoriteDirectors, int EraCenter, int EraWidth, MediaType? TypeLean);

    /// <param name="users">Regular users (5–150 interactions, most on the small side).</param>
    /// <param name="heavyUsers">Users with 700–1,000 interactions (the 500-signal level needs them).</param>
    public static EvalDataset Build(int users = 2_000, int heavyUsers = 60, int veryHeavyUsers = 2, int seed = DefaultSeed)
    {
        var catalog = BuildCatalog(seed: seed);
        var index = new SimulationIndex(catalog);
        var rng = new Random(seed + 1);
        var all = new List<EvalUser>();
        for (var u = 0; u < users + heavyUsers + veryHeavyUsers; u++)
        {
            var size = u < users ? 5 + (int)Math.Floor(Math.Pow(rng.NextDouble(), 2) * 145)
                : u < users + heavyUsers ? 700 + rng.Next(301)
                : 3_000;
            var label = u < users ? "regular" : u < users + heavyUsers ? "heavy" : "very-heavy";
            var taste = RandomTaste(rng, catalog);
            all.Add(new EvalUser(Id("user", u), label, Simulate(rng, catalog, index, taste, size)));
        }
        return new EvalDataset("synthetic-12k", catalog.Media, all);
    }

    public static Taste RandomTaste(Random rng, Catalog catalog)
    {
        var weights = Genres.ToDictionary(g => g.Name, _ => Normal(rng, 0, 0.15));
        var names = Genres.Select(g => g.Name).OrderBy(_ => rng.Next()).ToList();
        var liked = 2 + rng.Next(2);
        for (var i = 0; i < liked; i++) weights[names[i]] = 0.9 + 0.3 * rng.NextDouble();
        var disliked = 1 + rng.Next(2);
        for (var i = liked; i < liked + disliked; i++) weights[names[i]] = -(0.8 + 0.3 * rng.NextDouble());

        var prolific = catalog.Directors.Where(d => d.Titles.Count >= 6).ToList();
        var favorites = new HashSet<Guid>();
        if (rng.NextDouble() < 0.5)
        {
            var n = 1 + rng.Next(2);
            for (var i = 0; i < n; i++) favorites.Add(prolific[rng.Next(prolific.Count)].Id);
        }

        var typeLean = rng.NextDouble() switch { < 0.6 => (MediaType?)MediaType.Movie, < 0.8 => MediaType.TvShow, _ => null };
        return new Taste(weights, favorites, 1975 + rng.Next(50), 8 + rng.Next(18), typeLean);
    }

    public static double Utility(EvalMedia m, Taste t, Random rng)
    {
        double fit = 0, total = 0;
        for (var i = 0; i < m.Genres.Count; i++)
        {
            var w = i == 0 ? 1.0 : i == 1 ? 0.7 : 0.5;
            fit += w * t.GenreWeights.GetValueOrDefault(m.Genres[i]);
            total += w;
        }
        var genre = total == 0 ? 0 : fit / total;
        var director = m.Directors.Any(t.FavoriteDirectors.Contains) ? 1.0 : 0;
        var era = m.Year is { } y ? 0.35 * Math.Exp(-Math.Pow((y - t.EraCenter) / (double)t.EraWidth, 2)) : 0;
        var type = t.TypeLean is null ? 0 : m.Type == t.TypeLean ? 0.25 : -0.15;
        var quality = m.Rating is { } r ? 0.35 * ((double)r - 6.5) : 0;
        return genre + director + era + type + quality + Normal(rng, 0, 0.3);
    }

    /// <summary>Samplers over the catalog, built once and shared by every simulated user.</summary>
    public sealed class SimulationIndex
    {
        public SimulationIndex(Catalog catalog)
        {
            var media = catalog.Media;
            Popularity = new WeightedPicker(media.Select(m => Math.Pow(m.Popularity, 0.8)).ToArray());
            ByGenre = Genres.ToDictionary(g => g.Name, g => media.Select((m, i) => (m, i)).Where(x => x.m.Genres[0] == g.Name).Select(x => x.i).ToArray());
            ByGenrePick = ByGenre.ToDictionary(kv => kv.Key, kv => new WeightedPicker(kv.Value.Select(i => Math.Sqrt(media[i].Popularity)).ToArray()));
            Index = media.Select((m, i) => (m.Id, i)).ToDictionary(x => x.Id, x => x.i);
        }

        public WeightedPicker Popularity { get; }
        public Dictionary<string, int[]> ByGenre { get; }
        public Dictionary<string, WeightedPicker> ByGenrePick { get; }
        public Dictionary<Guid, int> Index { get; }
    }

    public static IReadOnlyList<EvalEvent> Simulate(Random rng, Catalog catalog, SimulationIndex idx, Taste taste, int size)
    {
        var media = catalog.Media;
        var popularity = idx.Popularity;
        var byGenre = idx.ByGenre;
        var byGenrePick = idx.ByGenrePick;
        var likedGenres = taste.GenreWeights.Where(kv => kv.Value > 0.5).Select(kv => kv.Key).ToArray();
        var directorTitles = catalog.Directors.Where(d => taste.FavoriteDirectors.Contains(d.Id)).SelectMany(d => d.Titles).ToArray();
        var index = idx.Index;

        var seen = new HashSet<int>();
        var events = new List<EvalEvent>(size);
        var at = Epoch.AddMinutes(rng.Next(0, 60 * 24 * 30));
        var guard = 0;
        while (events.Count < size && guard++ < size * 50)
        {
            var r = rng.NextDouble();
            int pick;
            if (r < 0.45) pick = popularity.Pick(rng);
            else if (r < 0.85 && likedGenres.Length > 0)
            {
                var g = likedGenres[rng.Next(likedGenres.Length)];
                if (byGenre[g].Length == 0) continue;
                pick = byGenre[g][byGenrePick[g].Pick(rng)];
            }
            else if (r < 0.92 && directorTitles.Length > 0) pick = index[directorTitles[rng.Next(directorTitles.Length)]];
            else pick = rng.Next(media.Count);
            if (!seen.Add(pick)) continue;

            var m = media[pick];
            var u = Utility(m, taste, rng);
            var action = u >= 1.15 ? (rng.NextDouble() < 0.3 ? EvalAction.Favorite : EvalAction.Like)
                : u >= 0.55 ? EvalAction.Like
                : u >= 0.2 ? (rng.NextDouble() < 0.6 ? EvalAction.Watched : EvalAction.Watchlist)
                : u >= -0.2 ? EvalAction.Skip
                : EvalAction.Dislike;
            at = at.AddMinutes(10 + rng.Next(600));
            events.Add(new EvalEvent(m.Id, action, at));
        }
        return events;
    }

    public static Guid Id(string kind, int n)
    {
        Span<byte> bytes = stackalloc byte[16];
        var hash = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes($"{kind}:{n}"));
        hash.CopyTo(bytes);
        return new Guid(bytes);
    }

    private static double Normal(Random rng, double mean, double sd)
    {
        var u1 = 1.0 - rng.NextDouble();
        var u2 = rng.NextDouble();
        return mean + sd * Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
    }

    /// <summary>Cumulative-weight sampler (binary search); deterministic for a given Random.</summary>
    public sealed class WeightedPicker
    {
        private readonly double[] _cumulative;

        public WeightedPicker(IReadOnlyList<double> weights)
        {
            _cumulative = new double[weights.Count];
            double sum = 0;
            for (var i = 0; i < weights.Count; i++) _cumulative[i] = sum += Math.Max(0, weights[i]);
        }

        public int Pick(Random rng)
        {
            var target = rng.NextDouble() * _cumulative[^1];
            var i = Array.BinarySearch(_cumulative, target);
            return Math.Min(_cumulative.Length - 1, i < 0 ? ~i : i);
        }
    }
}
