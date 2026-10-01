using CineMatch.Domain.Catalog;

namespace CineMatch.Application.Recommendations.V2;

/// <summary>Positive and negative evidence for one feature family (genres, directors, …), kept apart.</summary>
public sealed class FeatureFamily<TKey> where TKey : notnull
{
    private readonly Dictionary<TKey, (double Positive, double Negative)> _evidence;
    private readonly Dictionary<TKey, double> _affinity;

    internal FeatureFamily(Dictionary<TKey, (double Positive, double Negative)> evidence, double total, double shrinkage,
        double relativeShrinkage, IReadOnlyDictionary<TKey, double> catalogShare)
    {
        _evidence = evidence;
        Total = total;
        var k = shrinkage + relativeShrinkage * total;
        _affinity = evidence.ToDictionary(kv => kv.Key, kv => (kv.Value.Positive - kv.Value.Negative) / (kv.Value.Positive + kv.Value.Negative + k), evidence.Comparer);
        // What an average catalog title scores in this family: affinities are centred on it.
        Baseline = _affinity.Sum(kv => catalogShare.GetValueOrDefault(kv.Key) * kv.Value);
    }

    /// <summary>All (decayed, source-weighted) evidence the user has in this family.</summary>
    public double Total { get; }

    public double Baseline { get; }

    public IReadOnlyDictionary<TKey, (double Positive, double Negative)> Evidence => _evidence;

    /// <summary>(P − N) / (P + N + k + α·T) ∈ (−1, 1); 0 for values the user has no evidence on.</summary>
    public double Affinity(TKey key) => _affinity.GetValueOrDefault(key);

    public (double Positive, double Negative) EvidenceFor(TKey key) => _evidence.GetValueOrDefault(key);
}

public enum MatchState
{
    /// <summary>Too little evidence: no personal percentage is claimed.</summary>
    NotEnoughEvidence,
    LowConfidence,
    Confident,
}

/// <summary>
/// V2 taste profile: seven feature families with separate positive/negative evidence, shrinkage, bounded recency
/// decay, source weighting and genre IDF. Pure; built per request from the user's title signals.
/// </summary>
public sealed class TasteProfileV2
{
    private TasteProfileV2(EngineV2Options options, double evidence, IReadOnlySet<Guid> excluded,
        FeatureFamily<string> genres, FeatureFamily<Guid> directors, FeatureFamily<Guid> cast, FeatureFamily<int> eras,
        FeatureFamily<string> languages, FeatureFamily<MediaType> types, FeatureFamily<int> runtimes)
    {
        Options = options;
        Evidence = evidence;
        Excluded = excluded;
        Genres = genres;
        Directors = directors;
        Cast = cast;
        Eras = eras;
        Languages = languages;
        Types = types;
        Runtimes = runtimes;
    }

    public EngineV2Options Options { get; }

    /// <summary>Σ |decayed, source-weighted taste weight| over the user's titles.</summary>
    public double Evidence { get; }

    /// <summary>E / (E + K) ∈ [0, 1): continuous, no steps.</summary>
    public double Confidence => Evidence / (Evidence + Options.ConfidenceHalfPoint);

    public MatchState State => Evidence < Options.MinEvidenceForMatch ? MatchState.NotEnoughEvidence
        : Evidence < Options.ConfidentEvidence ? MatchState.LowConfidence
        : MatchState.Confident;

    /// <summary>Titles skipped <see cref="SignalSemanticsV2.ExcludeAfterSkips"/>+ times: hidden on every surface.</summary>
    public IReadOnlySet<Guid> Excluded { get; }

    public FeatureFamily<string> Genres { get; }
    public FeatureFamily<Guid> Directors { get; }
    public FeatureFamily<Guid> Cast { get; }
    public FeatureFamily<int> Eras { get; }
    public FeatureFamily<string> Languages { get; }
    public FeatureFamily<MediaType> Types { get; }
    public FeatureFamily<int> Runtimes { get; }

    /// <summary>Recency multiplier: 1 now, bounded below by the floor however old the signal.</summary>
    public static double Decay(DateTime atUtc, DateTime nowUtc, EngineV2Options options)
    {
        if (!options.UseDecay) return 1;
        var ageDays = Math.Max(0, (nowUtc - atUtc).TotalDays);
        return options.DecayFloor + (1 - options.DecayFloor) * Math.Exp(-ageDays / options.DecayTimeConstant.TotalDays);
    }

    public static TasteProfileV2 Build(IEnumerable<TitleSignal> signals, IReadOnlyDictionary<Guid, TitleFeatures> titles,
        CatalogStatsV2 stats, DateTime nowUtc, EngineV2Options? options = null)
    {
        options ??= EngineV2Options.Default;
        var genre = new Acc<string>(StringComparer.Ordinal);
        var director = new Acc<Guid>();
        var cast = new Acc<Guid>();
        var era = new Acc<int>();
        var language = new Acc<string>(StringComparer.Ordinal);
        var type = new Acc<MediaType>();
        var runtime = new Acc<int>();
        var excluded = new HashSet<Guid>();
        double evidence = 0;
        var idf = stats.GenreIdf;

        foreach (var s in signals)
        {
            if (SignalSemanticsV2.IsExcluded(s)) excluded.Add(s.MediaId);
            var weight = SignalSemanticsV2.TasteWeight(s);
            if (weight == 0 || !titles.TryGetValue(s.MediaId, out var t)) continue;
            var e = weight * Decay(s.LastActivityUtc, nowUtc, options);
            evidence += Math.Abs(e);

            foreach (var (g, w) in TitleVectorsV2.GenreCredits(t.Genres, idf)) genre.Add(g, e * w);
            foreach (var (d, w) in TitleVectorsV2.Split(t.Directors, t.Directors.Count)) director.Add(d, e * w);
            foreach (var (c, w) in TitleVectorsV2.Split(t.Cast, options.CastPerTitle)) cast.Add(c, e * w);
            if (TitleVectorsV2.Era(t.Year) is { } decade) era.Add(decade, e);
            if (TitleVectorsV2.Language(t.Language) is { } l) language.Add(l, e);
            type.Add(t.Type, e);
            if (TitleVectorsV2.RuntimeBucket(t.RuntimeMinutes) is { } r) runtime.Add(r, e);
        }

        var a = options.RelativeShrinkage;
        Func<double, double> saturate = options.UseSaturation ? x => Saturate(x, options) : x => x;
        return new TasteProfileV2(options, evidence, excluded,
            genre.Build(options.GenreShrinkage, a, stats.GenreShare, saturate),
            director.Build(options.DirectorShrinkage, a, stats.DirectorShare, saturate),
            cast.Build(options.CastShrinkage, a, stats.CastShare, saturate),
            era.Build(options.EraShrinkage, a, stats.EraShare, saturate),
            language.Build(options.LanguageShrinkage, a, stats.LanguageShare, saturate),
            type.Build(options.TypeShrinkage, a, stats.TypeShare, saturate),
            runtime.Build(options.RuntimeShrinkage, a, stats.RuntimeShare, saturate));
    }

    /// <summary>Linear up to the knee (confident evidence), then logarithmic: the 300th horror like adds far less than the 3rd.</summary>
    public static double Saturate(double evidence, EngineV2Options options)
    {
        var knee = options.ConfidentEvidence;
        return evidence <= knee ? evidence : knee + options.SaturationScale * Math.Log(1 + (evidence - knee) / options.SaturationScale);
    }

    private sealed class Acc<TKey>(IEqualityComparer<TKey>? comparer = null) where TKey : notnull
    {
        private readonly Dictionary<TKey, (double Positive, double Negative)> _values = new(comparer);

        public void Add(TKey key, double signed)
        {
            var (p, n) = _values.GetValueOrDefault(key);
            _values[key] = signed >= 0 ? (p + signed, n) : (p, n - signed);
        }

        public FeatureFamily<TKey> Build(double shrinkage, double relative, IReadOnlyDictionary<TKey, double> share, Func<double, double> saturate)
        {
            var values = _values.ToDictionary(kv => kv.Key, kv => (saturate(kv.Value.Positive), saturate(kv.Value.Negative)), _values.Comparer);
            return new(values, values.Values.Sum(v => v.Item1 + v.Item2), shrinkage, relative, share);
        }
    }
}
