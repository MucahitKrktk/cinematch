using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;

namespace CineMatch.UnitTests.Application;

/// <summary>Phase 13B.1 shadow engine: explicit interaction semantics, profile rules and scoring properties.</summary>
public sealed class ContentEngineV2Tests
{
    private static readonly DateTime Now = new(2026, 9, 25, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Nolan = Guid.NewGuid();
    private static readonly EngineV2Options Options = EngineV2Options.Default;

    private static TitleFeatures Title(string[] genres, decimal? rating = 7.5m, int? votes = null, double popularity = 50,
        Guid? director = null, MediaType type = MediaType.Movie, int year = 2015, string language = "en", int runtime = 110) =>
        new(Guid.NewGuid(), type, genres, director is { } d ? [d] : [Guid.NewGuid()], [Guid.NewGuid(), Guid.NewGuid()],
            year, language, runtime, rating, votes, popularity);

    private static TitleSignal Signal(TitleFeatures t, double weight, DateTime? at = null, InteractionSource source = InteractionSource.Detail,
        int skips = 0, bool removed = false, bool accepted = false) =>
        new(t.MediaId, weight, at ?? Now, source, skips, removed, accepted);

    private static (CatalogStatsV2 Stats, Dictionary<Guid, TitleFeatures> Titles) Catalog(IEnumerable<TitleFeatures> titles, EngineV2Options? options = null)
    {
        var list = titles.ToList();
        return (CatalogStatsV2.Build(list, options ?? Options), list.ToDictionary(t => t.MediaId));
    }

    private static TasteProfileV2 Profile(IEnumerable<TitleSignal> signals, (CatalogStatsV2 Stats, Dictionary<Guid, TitleFeatures> Titles) catalog, EngineV2Options? options = null) =>
        TasteProfileV2.Build(signals, catalog.Titles, catalog.Stats, Now, options ?? Options);

    private static IEnumerable<TitleFeatures> Filler(int count) =>
        Enumerable.Range(0, count).Select(i => Title([i % 3 == 0 ? "Dram" : i % 3 == 1 ? "Komedi" : "Aksiyon", "Dram"], 6.5m + i % 20 / 10m, popularity: 10 + i));

    [Fact]
    public void Feature_weights_are_the_fixed_phase_values_and_sum_to_one()
    {
        Assert.Equal([0.30, 0.25, 0.10, 0.10, 0.10, 0.075, 0.075],
            new[] { Options.GenreWeight, Options.DirectorWeight, Options.CastWeight, Options.EraWeight, Options.LanguageWeight, Options.TypeWeight, Options.RuntimeWeight });
        Assert.Equal(1.0, Options.GenreWeight + Options.DirectorWeight + Options.CastWeight + Options.EraWeight + Options.LanguageWeight + Options.TypeWeight + Options.RuntimeWeight, 9);
    }

    [Fact]
    public void Source_aware_coefficients_are_explicit()
    {
        var t = Title(["Dram"]);
        Assert.Equal(1.0, SignalSemanticsV2.TasteWeight(Signal(t, 1.0)));
        Assert.Equal(0.8, SignalSemanticsV2.TasteWeight(Signal(t, 1.0, source: InteractionSource.Onboarding)), 9);
        Assert.Equal(-0.1, SignalSemanticsV2.TasteWeight(Signal(t, 0, removed: true)), 9);
        Assert.Equal(0.3, SignalSemanticsV2.TasteWeight(Signal(t, 0, accepted: true)), 9);
        Assert.True(SignalSemanticsV2.TasteWeight(Signal(t, 0, accepted: true)) < SignalSemanticsV2.TasteWeight(Signal(t, 1.0)));
        Assert.True(Math.Abs(SignalSemanticsV2.TasteWeight(Signal(t, 0, removed: true))) < Math.Abs(SignalSemanticsV2.TasteWeight(Signal(t, -1.2))) / 10);
    }

    [Theory]
    [InlineData(1, 0.0, false)]
    [InlineData(2, 0.0, false)]
    [InlineData(3, -0.15, true)]
    [InlineData(5, -0.15, true)]
    public void One_or_two_skips_are_not_a_dislike_three_exclude(int skips, double weight, bool excluded)
    {
        var s = Signal(Title(["Dram"]), 0, skips: skips);
        Assert.Equal(weight, SignalSemanticsV2.TasteWeight(s), 9);
        Assert.Equal(excluded, SignalSemanticsV2.IsExcluded(s));
        Assert.True(SignalSemanticsV2.TasteWeight(s) > -1.2 / 4, "a skip never counts like a dislike");
    }

    [Fact]
    public void A_liked_title_skipped_later_keeps_its_like_but_is_hidden()
    {
        var s = Signal(Title(["Dram"]), 1.0, skips: 3);
        Assert.Equal(1.0, SignalSemanticsV2.TasteWeight(s));
        Assert.True(SignalSemanticsV2.IsExcluded(s));
    }

    [Fact]
    public void Signals_are_read_from_the_production_aggregate_and_its_events()
    {
        var media = Guid.NewGuid();
        var onboarding = UserMediaInteraction.Start(Guid.Empty, media);
        onboarding.React(Reaction.Like, InteractionSource.Onboarding, Now.AddDays(-1));
        var liked = SignalSemanticsV2.From(media, onboarding, onboarding.PendingEvents);
        Assert.Equal(1.0, liked.StateWeight);
        Assert.Equal(InteractionSource.Onboarding, liked.Source);

        var dropped = UserMediaInteraction.Start(Guid.Empty, media);
        dropped.AddToWatchlist(InteractionSource.Detail, Now.AddDays(-2));
        dropped.RemoveFromWatchlist(InteractionSource.Detail, Now.AddDays(-1));
        Assert.True(SignalSemanticsV2.From(media, dropped, dropped.PendingEvents).WatchlistRemovedUnwatched);

        // Watching removes the title from the watchlist (domain rule): that is not losing interest.
        var watched = UserMediaInteraction.Start(Guid.Empty, media);
        watched.AddToWatchlist(InteractionSource.Detail, Now.AddDays(-2));
        watched.MarkWatched(InteractionSource.Detail, Now.AddDays(-1));
        Assert.False(SignalSemanticsV2.From(media, watched, watched.PendingEvents).WatchlistRemovedUnwatched);

        var tonight = UserMediaInteraction.Start(Guid.Empty, media);
        tonight.AcceptRecommendation(InteractionSource.Tonight, Now);
        tonight.Skip(InteractionSource.Swipe, Now);
        var accepted = SignalSemanticsV2.From(media, tonight, tonight.PendingEvents);
        Assert.True(accepted.AcceptedRecommendation);
        Assert.Equal(1, accepted.SkipCount);
        Assert.Equal(0.3, SignalSemanticsV2.TasteWeight(accepted), 9);
    }

    [Fact]
    public void Decay_is_bounded_and_monotonic_and_can_be_switched_off()
    {
        Assert.Equal(1.0, TasteProfileV2.Decay(Now, Now, Options), 9);
        var halfYear = TasteProfileV2.Decay(Now.AddDays(-180), Now, Options);
        var tenYears = TasteProfileV2.Decay(Now.AddYears(-10), Now, Options);
        Assert.True(1 > halfYear && halfYear > tenYears);
        Assert.True(tenYears >= Options.DecayFloor);
        Assert.Equal(1.0, TasteProfileV2.Decay(Now.AddYears(-10), Now, Options with { UseDecay = false }));
    }

    [Fact]
    public void Positive_and_negative_evidence_are_kept_apart()
    {
        var liked = Title(["Korku"]);
        var disliked = Title(["Korku"]);
        var catalog = Catalog(Filler(40).Append(liked).Append(disliked));
        var p = Profile([Signal(liked, 1), Signal(disliked, -1.2)], catalog);
        var (pos, neg) = p.Genres.EvidenceFor("Korku");
        Assert.Equal(1.0, pos, 9);
        Assert.Equal(1.2, neg, 9);
        Assert.True(p.Genres.Affinity("Korku") < 0);
    }

    [Fact]
    public void Shrinkage_keeps_one_liked_film_from_dominating_a_director()
    {
        var films = Enumerable.Range(0, 4).Select(_ => Title(["Dram"], director: Nolan)).ToList();
        var catalog = Catalog(Filler(40).Concat(films));
        var once = Profile([Signal(films[0], 1)], catalog).Directors.Affinity(Nolan);
        var four = Profile(films.Select(f => Signal(f, 1)), catalog).Directors.Affinity(Nolan);
        Assert.InRange(once, 0.01, 0.4);
        Assert.True(four > once);
        Assert.True(four < 1);
    }

    [Fact]
    public void Genre_idf_gives_common_genres_less_credit()
    {
        var catalog = Catalog(Filler(60).Append(Title(["Western"])));
        var credits = TitleVectorsV2.GenreCredits(["Dram", "Western"], catalog.Stats.GenreIdf).ToDictionary(x => x.Genre, x => x.Weight);
        Assert.True(credits["Western"] > credits["Dram"], "the rare second genre outweighs the common first one");
        Assert.Equal(1.0, credits.Values.Sum(), 9);

        var plain = Catalog(Filler(60), Options with { UseGenreIdf = false });
        Assert.Null(plain.Stats.GenreIdf);
        var positional = TitleVectorsV2.GenreCredits(["Dram", "Western"], plain.Stats.GenreIdf).ToDictionary(x => x.Genre, x => x.Weight);
        Assert.True(positional["Dram"] > positional["Western"]);
    }

    [Fact]
    public void Confidence_is_continuous_and_grows_with_evidence()
    {
        var titles = Enumerable.Range(0, 30).Select(_ => Title(["Korku"])).ToList();
        var catalog = Catalog(Filler(40).Concat(titles));
        var confidences = Enumerable.Range(0, 30).Select(n => Profile(titles.Take(n).Select(t => Signal(t, 1)), catalog).Confidence).ToList();
        Assert.Equal(0, confidences[0]);
        Assert.All(confidences.Zip(confidences.Skip(1)), p => Assert.True(p.Second > p.First));
        Assert.All(confidences.Zip(confidences.Skip(1)), p => Assert.True(p.Second - p.First < 0.1, "no steps"));
    }

    [Fact]
    public void Cold_start_claims_no_personal_match()
    {
        var catalog = Catalog(Filler(40));
        var ranked = new ContentEngineV2().Rank(catalog.Titles.Values, Profile([], catalog), catalog.Stats);
        Assert.All(ranked, r =>
        {
            Assert.Equal(MatchState.NotEnoughEvidence, r.State);
            Assert.Null(r.PersonalMatch);
        });
        Assert.Equal(ranked.Select(r => r.MediaId), ranked.OrderByDescending(r => r.Prior).ThenBy(r => r.MediaId).Select(r => r.MediaId));
    }

    [Fact]
    public void Few_votes_cannot_lift_a_high_rating_above_an_established_one()
    {
        var catalog = Catalog(Filler(40));
        var hype = Title(["Dram"], 9.2m, votes: 12);
        var classic = Title(["Dram"], 8.3m, votes: 40_000);
        var unknown = Title(["Dram"], 9.2m);
        Assert.True(ContentEngineV2.Prior(classic, catalog.Stats, Options) > ContentEngineV2.Prior(hype, catalog.Stats, Options));
        Assert.True(ContentEngineV2.Prior(unknown, catalog.Stats, Options) > ContentEngineV2.Prior(classic, catalog.Stats, Options), "unknown vote count: the popular head keeps its rating");
    }

    [Fact]
    public void Prior_leads_with_little_evidence_and_taste_leads_with_a_lot()
    {
        // Horror is a minority genre; the acclaimed drama is a full rating point better.
        var horror = Enumerable.Range(0, 40).Select(_ => Title(["Korku"], 7.4m)).ToList();
        var acclaimed = Title(["Dram"], 8.4m, popularity: 90);
        var candidate = Title(["Korku"], 7.4m);
        var catalog = Catalog(Filler(300).Concat(horror).Append(acclaimed).Append(candidate));
        var engine = new ContentEngineV2();
        int Rank(TasteProfileV2 p, TitleFeatures t) => engine.Rank(catalog.Titles.Values, p, catalog.Stats).Select(r => r.MediaId).ToList().IndexOf(t.MediaId);

        var thin = Profile([Signal(horror[0], 1)], catalog);
        Assert.True(Rank(thin, acclaimed) < Rank(thin, candidate));
        var deep = Profile(horror.Select(h => Signal(h, 1)), catalog);
        Assert.True(Rank(deep, candidate) < Rank(deep, acclaimed));
        Assert.Equal(MatchState.Confident, deep.State);
        var scored = engine.Rank(catalog.Titles.Values, deep, catalog.Stats);
        Assert.True(scored.First(r => r.MediaId == candidate.MediaId).PersonalMatch > scored.First(r => r.MediaId == acclaimed.MediaId).PersonalMatch);
    }

    [Fact]
    public void Titles_skipped_three_times_are_excluded_from_ranking()
    {
        var target = Title(["Aksiyon"], 9m, popularity: 100);
        var catalog = Catalog(Filler(40).Append(target));
        var engine = new ContentEngineV2();
        Assert.Contains(target.MediaId, engine.Rank(catalog.Titles.Values, Profile([Signal(target, 0, skips: 2)], catalog), catalog.Stats).Select(r => r.MediaId));
        Assert.DoesNotContain(target.MediaId, engine.Rank(catalog.Titles.Values, Profile([Signal(target, 0, skips: 3)], catalog), catalog.Stats).Select(r => r.MediaId));
    }

    [Fact]
    public void Exploration_finds_least_explored_genres_but_never_disliked_ones()
    {
        var genres = new[] { "Dram", "Komedi", "Aksiyon", "Korku", "Western", "Belgesel", "Müzik", "Savaş" };
        var titles = genres.SelectMany(g => Enumerable.Range(0, 10).Select(_ => Title([g]))).ToList();
        var catalog = Catalog(titles);
        // A broad user who touched every genre, least of all Müzik and Savaş, and dislikes Savaş.
        var signals = titles.Where(t => t.Genres[0] is not ("Müzik" or "Savaş")).Select(t => Signal(t, 1))
            .Append(Signal(titles.First(t => t.Genres[0] == "Müzik"), 1))
            .Append(Signal(titles.First(t => t.Genres[0] == "Savaş"), -1.2));
        var explore = ContentEngineV2.UnderExploredGenres(Profile(signals, catalog), catalog.Stats);
        Assert.Contains("Müzik", explore);
        Assert.DoesNotContain("Savaş", explore);
        Assert.Empty(ContentEngineV2.UnderExploredGenres(Profile([], catalog), catalog.Stats));
    }

    [Fact]
    public void The_displayed_match_never_influences_the_ranking()
    {
        // Match % is derived from personal affinity after ranking; whether it is claimed at all changes no order.
        var horror = Enumerable.Range(0, 12).Select(_ => Title(["Korku"], 7.4m)).ToList();
        var catalog = Catalog(Filler(80).Concat(horror));
        var signals = horror.Take(6).Select(h => Signal(h, 1)).ToList();
        var engine = new ContentEngineV2();

        var claimed = engine.Rank(catalog.Titles.Values, Profile(signals, catalog), catalog.Stats);
        var unclaimed = engine.Rank(catalog.Titles.Values, Profile(signals, catalog, Options with { MinEvidenceForMatch = double.MaxValue }), catalog.Stats);

        Assert.Equal(claimed.Select(r => r.MediaId), unclaimed.Select(r => r.MediaId));
        Assert.All(claimed.Take(3), r => Assert.NotNull(r.PersonalMatch));
        Assert.All(unclaimed, r => Assert.Null(r.PersonalMatch));
    }
}
