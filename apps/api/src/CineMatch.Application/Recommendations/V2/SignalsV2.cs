using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;

namespace CineMatch.Application.Recommendations.V2;

/// <summary>What V2 knows about a title (all optional metadata may be missing).</summary>
public sealed record TitleFeatures(
    Guid MediaId,
    MediaType Type,
    IReadOnlyList<string> Genres,
    IReadOnlyList<Guid> Directors,
    IReadOnlyList<Guid> Cast,
    int? Year,
    string? Language,
    int? RuntimeMinutes,
    decimal? Rating,
    int? VoteCount,
    double Popularity,
    bool HasPoster = true);

/// <summary>
/// One title the user has done something with. <see cref="StateWeight"/> is the production meaning of the current state
/// (<see cref="TasteProfile.WeightOf"/>: favorite +2, like +1, dislike −1.2, rating ±1, watched-only +0.25, watchlist +0.5),
/// so V2 never re-interprets the domain; the other fields carry what the state alone cannot express.
/// </summary>
/// <param name="Source">Where the latest opinion came from (onboarding picks count a little less).</param>
/// <param name="SkipCount">"Geç" events for the title.</param>
/// <param name="WatchlistRemovedUnwatched">Taken off the watchlist without watching it.</param>
/// <param name="AcceptedRecommendation">"Bunu İzle" on a Tonight decision.</param>
public sealed record TitleSignal(
    Guid MediaId,
    double StateWeight,
    DateTime LastActivityUtc,
    InteractionSource Source = InteractionSource.Unknown,
    int SkipCount = 0,
    bool WatchlistRemovedUnwatched = false,
    bool AcceptedRecommendation = false);

/// <summary>V2 interaction semantics — explicit constants, unit-tested, never tuned on the benchmark.</summary>
public static class SignalSemanticsV2
{
    /// <summary>Onboarding picks are quick bulk answers: slightly less weight than organic opinions.</summary>
    public const double OnboardingMultiplier = 0.8;

    /// <summary>Very weak negative: interest faded.</summary>
    public const double WatchlistRemovalWeight = -0.1;

    /// <summary>Weak positive: chose it tonight (never a like).</summary>
    public const double AcceptedRecommendationWeight = 0.3;

    /// <summary>From this many skips the title is excluded on every surface.</summary>
    public const int ExcludeAfterSkips = 3;

    /// <summary>A repeatedly skipped title says a little about taste; one or two skips say nothing.</summary>
    public const double RepeatedSkipWeight = -0.15;

    public static double SourceMultiplier(InteractionSource source) => source == InteractionSource.Onboarding ? OnboardingMultiplier : 1.0;

    /// <summary>Signed taste weight of a title before recency decay.</summary>
    public static double TasteWeight(TitleSignal s)
    {
        var weight = s.StateWeight;
        if (weight == 0 && s.WatchlistRemovedUnwatched) weight = WatchlistRemovalWeight;
        if (weight <= 0 && s.AcceptedRecommendation) weight = Math.Max(weight, 0) + AcceptedRecommendationWeight;
        if (weight <= 0 && s.SkipCount >= ExcludeAfterSkips) weight = Math.Min(weight, RepeatedSkipWeight);
        return weight * SourceMultiplier(s.Source);
    }

    public static bool IsExcluded(TitleSignal s) => s.SkipCount >= ExcludeAfterSkips;

    /// <summary>
    /// Builds a title's signal from the current state (production meaning) and its append-only event log
    /// (skips, watchlist removals, accepted recommendations and sources, which the state alone does not keep).
    /// </summary>
    public static TitleSignal From(Guid mediaId, UserMediaInteraction? state, IEnumerable<InteractionEvent> events)
    {
        var skipCount = 0;
        var removed = false;
        var accepted = false;
        var last = DateTime.MinValue;
        var source = InteractionSource.Unknown;
        foreach (var e in events)
        {
            switch (e.Type)
            {
                case InteractionType.Skipped: skipCount++; break;
                case InteractionType.WatchlistRemoved: removed = true; break;
                case InteractionType.RecommendationAccepted: accepted = true; break;
            }
            if (e.OccurredAtUtc >= last)
            {
                last = e.OccurredAtUtc;
                if (IsOpinion(e.Type)) source = e.Source;
            }
        }

        var hasState = state is { HasState: true };
        return new TitleSignal(
            mediaId,
            hasState ? TasteProfile.WeightOf(state!) : 0,
            last == DateTime.MinValue ? state?.UpdatedAtUtc ?? DateTime.MinValue : last,
            source,
            skipCount,
            WatchlistRemovedUnwatched: removed && !(state?.IsWatched ?? false) && !(state?.InWatchlist ?? false),
            AcceptedRecommendation: accepted);
    }

    private static bool IsOpinion(InteractionType type) => type is InteractionType.Liked or InteractionType.Disliked
        or InteractionType.Favorited or InteractionType.Rated or InteractionType.Watched or InteractionType.WatchlistAdded;
}

/// <summary>
/// Fixed V2 parameters (Phase 13B.1: set before benchmarking, not tuned). Ablations switch single parts off.
/// </summary>
public sealed record EngineV2Options
{
    /// <summary>Phase 13B.3 (current) configuration.</summary>
    public static readonly EngineV2Options Default = new();

    /// <summary>Phase 13B.3 algorithm under the pre-13C Home exclusion (reproduces the archived 13B.3 run).</summary>
    public static readonly EngineV2Options Phase13B3Legacy = Default with { HomeExclusion = HomeExclusionMode.Legacy };

    /// <summary>Phase 13B.2 pipeline: wide candidates + MMR/taste/exploration slots, standardised over the whole pool.</summary>
    public static readonly EngineV2Options Phase13B2 = Default with { UseHybridComposition = false, UseCoreScale = false, HomeExclusion = HomeExclusionMode.Legacy };

    /// <summary>Phase 13B.1: multi-feature scoring on the fixed top-500 pool, plain relevance order, no saturation.</summary>
    public static readonly EngineV2Options Phase13B1 = Phase13B2 with
    {
        UseCandidateGeneration = false,
        UseSaturation = false,
        UseDiversityRerank = false,
        UseTasteSlot = false,
        UseHomeExplorationSlot = false,
        UsePopularityCredibility = false,
    };

    public double GenreWeight { get; init; } = 0.30;
    public double DirectorWeight { get; init; } = 0.25;
    public double CastWeight { get; init; } = 0.10;
    public double EraWeight { get; init; } = 0.10;
    public double LanguageWeight { get; init; } = 0.10;
    public double TypeWeight { get; init; } = 0.075;
    public double RuntimeWeight { get; init; } = 0.075;

    /// <summary>Genre credit and matching weighted by ln(1 + N / df): common genres cannot take a profile over.</summary>
    public bool UseGenreIdf { get; init; } = true;

    /// <summary>Bounded recency decay: <c>floor + (1 − floor)·e^(−age/τ)</c>.</summary>
    public bool UseDecay { get; init; } = true;
    public double DecayFloor { get; init; } = 0.35;
    public TimeSpan DecayTimeConstant { get; init; } = TimeSpan.FromDays(180);

    /// <summary>
    /// Shrinkage per feature family: affinity = (P − N) / (P + N + k). Larger k = more evidence needed before a value
    /// matters (a single liked film by a director must not dominate).
    /// </summary>
    public double GenreShrinkage { get; init; } = 2.0;
    public double DirectorShrinkage { get; init; } = 2.0;
    public double CastShrinkage { get; init; } = 3.0;
    public double EraShrinkage { get; init; } = 3.0;
    public double LanguageShrinkage { get; init; } = 3.0;
    public double TypeShrinkage { get; init; } = 5.0;
    public double RuntimeShrinkage { get; init; } = 4.0;

    /// <summary>
    /// Relative shrinkage: each family's prior also grows with the user's total evidence in that family
    /// (k + α·T), so an affinity measures how much a value stands out for this user, and a heavy user's profile does
    /// not saturate to "likes everything they ever touched".
    /// </summary>
    public double RelativeShrinkage { get; init; } = 0.25;

    /// <summary>Top-billed cast members considered per title.</summary>
    public int CastPerTitle { get; init; } = 3;

    /// <summary>Confidence = E / (E + K), E = recency-weighted evidence (continuous, no steps).</summary>
    public double ConfidenceHalfPoint { get; init; } = 10.0;

    /// <summary>Below this evidence no personal percentage is shown (<see cref="MatchState.NotEnoughEvidence"/>).</summary>
    public double MinEvidenceForMatch { get; init; } = 3.0;

    /// <summary>Evidence at which the match is no longer "low confidence".</summary>
    public double ConfidentEvidence { get; init; } = 10.0;

    /// <summary>
    /// Bayesian rating: m pseudo-votes at the catalog mean, so a 9.0 from a handful of votes cannot outrank an
    /// established 8.3. When the vote count is unknown, the popularity percentile stands in for credibility (Phase 13B.2:
    /// with long-tail candidates, "unknown = fully reliable" let obscure high ratings flood the lists).
    /// </summary>
    public double PriorVotes { get; init; } = 100;

    /// <summary>Upper bound of the personal share of the rank score (V1's high-confidence taste weight): quality never vanishes.</summary>
    public double MaxPersonalWeight { get; init; } = 0.8;

    /// <summary>
    /// Floor of the affinity spread used to standardise it: affinity differences smaller than this (about one family
    /// moving by a sixth of its range) are treated as noise, not amplified to a full standard deviation.
    /// </summary>
    public double MinAffinitySpread { get; init; } = 0.02;
    public double QualityWeight { get; init; } = 0.8;
    public double PopularityWeight { get; init; } = 0.2;

    // ---- Phase 13B.2: candidate generation, saturation, re-ranking, exploration (each switchable for ablations) ----

    /// <summary>Multi-source candidates (<see cref="CandidateGeneratorV2"/>); off = the fixed top-500-by-popularity pool.</summary>
    public bool UseCandidateGeneration { get; init; } = true;

    /// <summary>
    /// Diminishing returns for repeated evidence on one feature value: linear up to the knee, logarithmic beyond
    /// (<c>K + S·ln(1 + (x − K)/S)</c>). The knee is the confident-evidence level, so thin profiles are untouched.
    /// </summary>
    public bool UseSaturation { get; init; } = true;
    public double SaturationScale { get; init; } = 10.0;

    /// <summary>MMR re-ranking plus a primary-genre cap per block of ten (<see cref="RerankerV2"/>).</summary>
    public bool UseDiversityRerank { get; init; } = true;

    /// <summary>MMR trade-off: λ·relevance − (1 − λ)·max similarity to what is already chosen (relevance-heavy).</summary>
    public double MmrLambda { get; init; } = 0.8;

    /// <summary>No primary genre fills more than this share of a block of ten.</summary>
    public double MaxPrimaryGenreShare { get; init; } = 0.5;

    /// <summary>
    /// Taste slot: position 5 of every block of ten goes to the best-scoring candidate whose personal affinity is at
    /// least <see cref="TasteSlotRelative"/> of the strongest affinity among the candidates. The counterpart of the
    /// exploration slot: while confidence is low the prior dominates the blend, and the user's strongest specific signal
    /// would otherwise never show.
    /// </summary>
    public bool UseTasteSlot { get; init; } = true;
    public double TasteSlotRelative { get; init; } = 0.5;

    /// <summary>Exploration picks (little-evidence, good-quality areas) on Home/"Sana özel" and Swipe.</summary>
    public bool UseExploration { get; init; } = true;

    /// <summary>One exploration slot in every this many Home/"Sana özel" positions (Swipe keeps SwipeMix's rhythm).</summary>
    public int ExplorationEvery { get; init; } = 10;

    // Fixed source budgets: bounded, measurable pool (under ~1,000 titles), never a catalog scan.
    /// <summary>The V1 pool size: the generated pool is a superset of the fixed pool, so no source removes a candidate V1 had.</summary>
    public int PopularSourceSize { get; init; } = 500;
    /// <summary>
    /// Catalog-wide best-by-prior titles. 0 (off): the quality/popularity source is the popular head ranked by the
    /// prior; the long tail enters only through personal sources and controlled exploration (an uncontrolled
    /// quality source flooded the lists with obscure titles — measured in Phase 13B.2).
    /// </summary>
    public int QualitySourceSize { get; init; } = 0;
    public int GenreSourceGenres { get; init; } = 3;
    public int GenreSourceSize { get; init; } = 60;
    public int PersonSourcePeople { get; init; } = 8;
    public int DirectorSourceSize { get; init; } = 25;
    public int CastSourceSize { get; init; } = 15;
    /// <summary>A director / actor feeds candidates from this affinity on ("strong", "meaningful").</summary>
    public double PersonSourceMinAffinity { get; init; } = 0.15;
    public int AttributeSourceCombos { get; init; } = 2;
    public int AttributeSourceSize { get; init; } = 40;
    public int NeighborSeeds { get; init; } = 10;
    public int NeighborSourceSize { get; init; } = 5;
    public int TrendSourceSize { get; init; } = 20;
    /// <summary>Per exploration genre: this many long-tail quality titles, of which a daily-seeded sample is taken.</summary>
    public int ExplorationSourceDepth { get; init; } = 40;
    public int ExplorationSourceSample { get; init; } = 8;

    /// <summary>
    /// Which titles the Home surface hides. A surface rule shared with V1 (<see cref="HomeExclusion"/>), not part of the
    /// frozen B3 algorithm; the 13B.1/13B.2/13B.3 presets keep <see cref="HomeExclusionMode.Legacy"/> to reproduce their archived runs.
    /// </summary>
    public HomeExclusionMode HomeExclusion { get; init; } = HomeExclusionMode.Current;

    // ---- Phase 13B.3: hybrid composition (candidate generation and final top-K composition are separate stages) ----

    /// <summary>
    /// Slot-based final composition (<see cref="HybridComposerV2"/>): relevance slots, MMR diversity slots and an
    /// exploration slot per block of ten, with a relevance floor for the non-relevance slots. Off = Phase 13B.2's
    /// <see cref="RerankerV2"/>.
    /// </summary>
    public bool UseHybridComposition { get; init; } = true;

    /// <summary>
    /// Standardise prior and affinity over the popular-head candidates only (the V1/13B.1 pool), so long-tail
    /// candidates entering the pool cannot shift the scale of every score (and so suppress ordinary relevance
    /// candidates). Off = standardised over the whole generated pool (13B.2).
    /// </summary>
    public bool UseCoreScale { get; init; } = true;

    /// <summary>Slots per block of ten: R relevance, D diversity (MMR), E exploration. Explicit and tested.</summary>
    public string SlotPattern { get; init; } = "RRRRRDRDRE";
    public bool UseDiversitySlot { get; init; } = true;

    /// <summary>MMR trade-off inside a diversity slot: equal weight to relevance and to novelty against the chosen titles (the floor protects relevance).</summary>
    public double DiversityLambda { get; init; } = 0.5;
    public bool UseExplorationSlot { get; init; } = true;

    /// <summary>
    /// Relative relevance rr = (score − median score) / (best score − median score). Diversity/exploration slots may
    /// only pick candidates with rr at or above these floors: diversity "at least halfway to the best", exploration
    /// "better than a typical candidate". Set a priori from that reading, not tuned on the benchmark.
    /// </summary>
    public bool UseRelevanceFloor { get; init; } = true;
    public double DiversityFloor { get; init; } = 0.5;
    public double ExplorationFloor { get; init; } = 0.0;

    /// <summary>
    /// Two lanes. Popular-head candidates ("core lane") fill the relevance slots; a candidate from the long tail takes a
    /// relevance slot only if its relative relevance reaches this floor. At 1.0 (default) that means only when it is the
    /// single strongest candidate, so the tail enters through the diversity and exploration slots (each with its own
    /// floor) and cannot displace the core lane's relevance ranking just by being in a wide pool.
    /// Phase 13B.3 measured a priori floors of 0.5/0.75 as ineffective (the top of the score ranking is full of tail
    /// candidates that clear them); the lane separation is the structural choice, made after that measurement and
    /// reported with the whole sensitivity table. Off together with the other floors when
    /// <see cref="UseRelevanceFloor"/> is false.
    /// </summary>
    public double TailRelevanceFloor { get; init; } = 1.0;

    // ---- Phase 13B.1/13B.2 compatibility switches (presets above) ----

    /// <summary>Home/"Sana özel" exploration slot of <see cref="RerankerV2"/> (13B.2); 13B.1 had none.</summary>
    public bool UseHomeExplorationSlot { get; init; } = true;

    /// <summary>Unknown vote count → popularity percentile as credibility (13B.2+); off = the rating as-is (13B.1).</summary>
    public bool UsePopularityCredibility { get; init; } = true;
}
