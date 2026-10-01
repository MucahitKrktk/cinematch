using CineMatch.Application.Browse;
using CineMatch.Application.Recommendations;
using CineMatch.Application.Taste;
using CineMatch.Application.Tonight;
using CineMatch.Domain.Catalog;

namespace CineMatch.UnitTests.Application;

public sealed class TonightDecisionTests
{
    private static readonly HeuristicRecommendationEngine Engine = new();
    private static int _next;

    /// <summary>Genre names equal slugs here; the engine and taste profile only need them to be consistent.</summary>
    private static TonightCandidate Title(
        string genres, int? runtime = 100, decimal? rating = 7.5m, MediaType type = MediaType.Movie, int year = 2015, double popularity = 50) =>
        new(Guid.Parse($"00000000-0000-0000-0000-{Interlocked.Increment(ref _next):D12}"), type, year, runtime, popularity, rating,
            genres.Split(' ').Select(g => new GenreRef(g, g)).ToList(), HasBackdrop: true);

    private static TonightCandidate Series(string genres, int? episode = 45, decimal? rating = 7.5m) => Title(genres, episode, rating, MediaType.TvShow);

    private static TonightOutcome Decide(
        IReadOnlyCollection<TonightCandidate> catalog,
        TonightConstraints? constraints = null,
        TonightHistory? history = null,
        TasteProfile? taste = null,
        IReadOnlySet<Guid>? shown = null) =>
        TonightDecision.Decide(
            catalog, constraints ?? new TonightConstraints("dark", CatalogTypeFilter.All, TonightTime.Any),
            history ?? TonightHistory.None, shown ?? new HashSet<Guid>(), taste ?? TasteProfile.Empty, Engine, 100);

    private static TonightHistory History(IEnumerable<Guid>? blocked = null, IEnumerable<Guid>? seen = null, IEnumerable<Guid>? skipped = null, IEnumerable<Guid>? watchlist = null) =>
        new((blocked ?? []).ToHashSet(), (seen ?? []).ToHashSet(), (skipped ?? []).ToHashSet(), (watchlist ?? []).ToHashSet());

    private static TasteProfile Likes(string genre, int count) =>
        TasteProfile.From(Enumerable.Range(0, count).Select(i => new TasteSignal(Guid.NewGuid(), $"Liked {i}", [genre], 1)));

    private static IEnumerable<TonightPick> All(TonightOutcome o) => o.Primary is null ? [] : [o.Primary, .. o.Alternatives];

    [Fact]
    public void Returns_one_primary_and_at_most_two_alternatives_within_the_mood()
    {
        var catalog = new[] { Title("crime thriller"), Title("mystery"), Title("horror"), Title("thriller drama"), Title("comedy") };

        var outcome = Decide(catalog);

        Assert.NotNull(outcome.Primary);
        Assert.Equal(TonightDecision.MaxAlternatives, outcome.Alternatives.Count);
        Assert.All(All(outcome), p => Assert.Contains(p.Candidate.Genres, g => CatalogPresets.Moods["dark"].Contains(g.Slug)));
        Assert.All(All(outcome), p => Assert.Empty(p.Relaxed));
        Assert.Equal(2, outcome.Remaining); // one more dark title + the well-rated comedy as a quality fallback
    }

    [Theory]
    [InlineData(CatalogTypeFilter.Movie, MediaType.Movie)]
    [InlineData(CatalogTypeFilter.TvShow, MediaType.TvShow)]
    public void Media_type_is_never_violated_even_by_fallbacks(CatalogTypeFilter filter, MediaType expected)
    {
        var catalog = new[] { Title("crime", rating: 9m), Series("crime", rating: 9m), Title("comedy", rating: 8m), Series("family", rating: 8m) };

        var outcome = Decide(catalog, new TonightConstraints("dark", filter, TonightTime.Any));

        Assert.All(All(outcome), p => Assert.Equal(expected, p.Candidate.Type));
    }

    [Fact]
    public void Any_type_can_mix_movies_and_series()
    {
        var catalog = new[] { Title("crime thriller", rating: 8.5m), Title("crime thriller", rating: 8.4m), Series("crime mystery", rating: 8m) };

        var outcome = Decide(catalog);

        Assert.Contains(All(outcome), p => p.Candidate.Type == MediaType.TvShow);
    }

    [Fact]
    public void Movie_runtime_limit_is_respected_and_series_compare_episode_length()
    {
        var shortFilm = Title("thriller", runtime: 88, rating: 7m);
        var longFilm = Title("thriller", runtime: 160, rating: 9m);
        var shortEpisodes = Series("crime", episode: 28, rating: 7m);
        var longEpisodes = Series("crime", episode: 58, rating: 9m);

        var outcome = Decide([shortFilm, longFilm, shortEpisodes, longEpisodes], new TonightConstraints("dark", CatalogTypeFilter.All, TonightTime.Short));

        Assert.Equal(TonightDecision.Exact, outcome.Primary!.Stage);
        Assert.Contains(outcome.Primary.Candidate, new[] { shortFilm, shortEpisodes });
        Assert.Equal(90, TonightDecision.LimitFor(MediaType.Movie, TonightTime.Short));
        Assert.Equal(60, TonightDecision.LimitFor(MediaType.TvShow, TonightTime.Medium));
        Assert.DoesNotContain(All(outcome), p => p.Candidate == longFilm && p.Stage < TonightDecision.QualityFallback);
    }

    [Fact]
    public void Optional_genre_and_era_narrow_the_decision()
    {
        var old = Title("crime", year: 1995, rating: 9m);
        var recentMystery = Title("mystery thriller", year: 2016, rating: 7m);
        var recentCrime = Title("crime", year: 2018, rating: 9m);

        var byGenre = Decide([old, recentMystery, recentCrime], new TonightConstraints("dark", CatalogTypeFilter.All, TonightTime.Any, Genre: "mystery"));
        var byEra = Decide([old, recentMystery, recentCrime], new TonightConstraints("dark", CatalogTypeFilter.All, TonightTime.Any, Era: "1980-1999"));

        Assert.Equal(recentMystery, byGenre.Primary!.Candidate);
        Assert.Equal(old, byEra.Primary!.Candidate);
        // Alternatives outside the refinement say so.
        Assert.All(byGenre.Alternatives, a => Assert.Contains(TonightRelaxation.Genre, a.Relaxed));
    }

    [Fact]
    public void Blocked_titles_are_never_suggested()
    {
        var disliked = Title("crime", rating: 9.5m);
        var other = Title("thriller", rating: 6m);

        var outcome = Decide([disliked, other], history: History(blocked: [disliked.Id]));
        var nothing = Decide([disliked], history: History(blocked: [disliked.Id]));

        Assert.Equal(other, outcome.Primary!.Candidate);
        Assert.Null(nothing.Primary);
    }

    [Fact]
    public void Seen_titles_are_avoided_but_return_as_a_disclosed_fallback()
    {
        var seen = Title("crime", rating: 9.5m);
        var unseen = Title("thriller", rating: 6.5m);

        var withUnseen = Decide([seen, unseen], history: History(seen: [seen.Id]));
        var onlySeen = Decide([seen], history: History(seen: [seen.Id]));

        Assert.Equal(unseen, withUnseen.Primary!.Candidate);
        Assert.Equal(seen, onlySeen.Primary!.Candidate);
        Assert.Equal([TonightRelaxation.Rewatch], onlySeen.Primary.Relaxed);
    }

    [Fact]
    public void Watchlist_titles_get_a_small_boost()
    {
        var a = Title("crime", rating: 7.5m);
        var b = Title("crime", rating: 7.5m);

        var plain = Decide([a, b]);
        var withWatchlist = Decide([a, b], history: History(watchlist: [b.Id]));

        Assert.Equal(a, plain.Primary!.Candidate); // tie → id
        Assert.Equal(b, withWatchlist.Primary!.Candidate);
    }

    [Fact]
    public void Personalisation_strength_follows_profile_confidence()
    {
        var acclaimed = Title("crime", rating: 8.5m);
        var liked = Title("thriller", rating: 7m);

        Assert.Equal(acclaimed, Decide([acclaimed, liked]).Primary!.Candidate);
        Assert.Equal(acclaimed, Decide([acclaimed, liked], taste: Likes("thriller", 1)).Primary!.Candidate); // new profile: prior wins
        Assert.Equal(liked, Decide([acclaimed, liked], taste: Likes("thriller", 12)).Primary!.Candidate); // mature profile
    }

    [Fact]
    public void Same_inputs_give_the_same_decision_regardless_of_order()
    {
        var catalog = Enumerable.Range(0, 30)
            .Select(i => Title(i % 3 == 0 ? "crime thriller" : i % 3 == 1 ? "mystery drama" : "horror", rating: 6 + i % 7 * 0.5m, popularity: 10 + i))
            .ToList();
        var taste = Likes("mystery", 6);

        var first = Decide(catalog, taste: taste);
        var second = Decide(Enumerable.Reverse(catalog).ToList(), taste: taste);

        Assert.Equal(All(first).Select(p => p.Candidate.Id), All(second).Select(p => p.Candidate.Id));
    }

    [Fact]
    public void Alternatives_prefer_meaningful_variety_over_near_duplicates()
    {
        var scifiThrillers = Enumerable.Range(0, 4).Select(i => Title("thriller science-fiction", rating: 8.4m - i * 0.05m)).ToList();
        var crime = Title("crime drama", rating: 7.9m);
        var mystery = Title("mystery comedy", rating: 7.8m);

        var outcome = Decide([.. scifiThrillers, crime, mystery]);

        Assert.Equal(scifiThrillers[0], outcome.Primary!.Candidate);
        Assert.Equal(new[] { crime, mystery }.Select(c => c.Id).Order(), outcome.Alternatives.Select(a => a.Candidate.Id).Order());
    }

    [Fact]
    public void Fallback_stages_relax_runtime_then_mood_then_quality_and_disclose_it()
    {
        var constraints = new TonightConstraints("dark", CatalogTypeFilter.Movie, TonightTime.Short);
        var slightlyLong = Title("crime", runtime: 100);
        var broadened = Title("drama", runtime: 85); // drama is a neighbour of "dark"
        var acclaimed = Title("comedy", runtime: 80, rating: 8.5m);
        var weak = Title("comedy", runtime: 80, rating: 6m);

        Assert.Equal([TonightRelaxation.Runtime], Decide([slightlyLong, weak], constraints).Primary!.Relaxed);
        Assert.Equal(TonightDecision.RuntimeStretched, Decide([slightlyLong], constraints).Primary!.Stage);
        Assert.Equal(TonightDecision.MoodBroadened, Decide([broadened, weak], constraints).Primary!.Stage);
        var quality = Decide([acclaimed, weak], constraints);
        Assert.Equal(acclaimed, quality.Primary!.Candidate);
        Assert.Equal(TonightDecision.QualityFallback, quality.Primary.Stage);
        Assert.Contains(TonightRelaxation.Mood, quality.Primary.Relaxed);
        Assert.Empty(quality.Alternatives); // the weak comedy fits nothing
    }

    [Fact]
    public void Exact_matches_win_over_better_scored_relaxed_titles()
    {
        var exact = Title("crime", runtime: 88, rating: 6.5m);
        var relaxed = Title("crime", runtime: 100, rating: 9m);

        var outcome = Decide([exact, relaxed], new TonightConstraints("dark", CatalogTypeFilter.Movie, TonightTime.Short));

        Assert.Equal(exact, outcome.Primary!.Candidate);
        Assert.Equal(relaxed, Assert.Single(outcome.Alternatives).Candidate);
    }

    [Fact]
    public void Rerolls_exclude_shown_titles_until_exhausted()
    {
        var catalog = Enumerable.Range(0, 5).Select(i => Title("crime", rating: 7 + i * 0.3m)).ToList();

        var first = Decide(catalog);
        var shown = All(first).Select(p => p.Candidate.Id).ToHashSet();
        var second = Decide(catalog, shown: shown);
        shown.UnionWith(All(second).Select(p => p.Candidate.Id));
        var third = Decide(catalog, shown: shown);

        Assert.Equal(2, first.Remaining);
        Assert.Empty(All(second).Select(p => p.Candidate.Id).Intersect(All(first).Select(p => p.Candidate.Id)));
        Assert.Equal(0, second.Remaining);
        Assert.Null(third.Primary);
    }

    [Fact]
    public void Empty_catalog_or_impossible_type_gives_no_decision()
    {
        Assert.Null(Decide([]).Primary);
        Assert.Null(Decide([Title("crime")], new TonightConstraints("dark", CatalogTypeFilter.TvShow, TonightTime.Any)).Primary);
    }

    [Fact]
    public void Similarity_rewards_shared_genres_and_type()
    {
        var a = Title("crime thriller");
        Assert.Equal(1, TonightDecision.Similarity(a, a), 3);
        Assert.True(TonightDecision.Similarity(a, Title("crime drama")) > TonightDecision.Similarity(a, Series("comedy")));
    }
}
