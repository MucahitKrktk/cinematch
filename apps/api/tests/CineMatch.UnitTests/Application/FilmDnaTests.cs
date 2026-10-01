using System.Text.Json;
using CineMatch.Application.Recommendations;
using CineMatch.Application.Taste;
using CineMatch.Domain.Catalog;

namespace CineMatch.UnitTests.Application;

public sealed class FilmDnaTests
{
    private static readonly GenreRef SciFi = new("science-fiction", "Bilim Kurgu");
    private static readonly GenreRef Thriller = new("thriller", "Gerilim");
    private static readonly GenreRef Drama = new("drama", "Dram");
    private static readonly GenreRef Romance = new("romance", "Romantik");
    private static readonly GenreRef Comedy = new("comedy", "Komedi");
    private static int _n;

    private static TasteInput Input(double weight, int year = 2015, int runtime = 120, MediaType type = MediaType.Movie, byte? rating = null, params GenreRef[] genres) =>
        new(Guid.NewGuid(), $"T{++_n}", type, year, runtime, genres, weight, rating, 7.5m, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(_n));

    private static readonly double Like = 1, Favorite = 2, Dislike = -1.2, WatchedOnly = 0.25;

    private static List<TasteInput> Mature() =>
    [
        Input(Favorite, 2014, 169, genres: [SciFi, Drama]),
        Input(Favorite, 2017, 164, genres: [SciFi, Thriller]),
        Input(Like, 2016, 116, genres: [SciFi, Drama]),
        Input(Like, 2013, 153, genres: [Thriller, Drama]),
        Input(Like, 2019, 122, genres: [Thriller]),
        Input(Like, 2021, 155, genres: [SciFi]),
        Input(Like, 2010, 148, genres: [SciFi, Thriller]),
        Input(Like, 2022, 100, type: MediaType.TvShow, genres: [Drama]),
        Input(Like, 2001, 95, genres: [Drama]),
        Input(Like, 1995, 127, genres: [Thriller, Drama]),
        Input(Like, 2018, 100, type: MediaType.TvShow, genres: [SciFi, Drama]),
        Input(Dislike, 2016, 128, genres: [Romance, Comedy]),
        Input(Dislike, 2023, 106, genres: [Romance]),
        Input(WatchedOnly, 2012, 90, genres: [Comedy]),
    ];

    [Fact]
    public void A_new_user_gets_no_dimensions()
    {
        var dna = FilmDna.Calculate([]);

        Assert.Equal(TasteStage.Starting, dna.Stage);
        Assert.Empty(dna.TopGenres);
        Assert.Null(dna.Eras);
        Assert.Null(dna.Types);
        Assert.Null(dna.Runtimes);
        Assert.Empty(dna.Representative);
    }

    [Fact]
    public void Onboarding_only_profiles_are_still_starting_and_hide_distributions()
    {
        var dna = FilmDna.Calculate([Input(Like, genres: [SciFi]), Input(Like, genres: [Drama]), Input(Favorite, genres: [SciFi])]);

        Assert.Equal(TasteStage.Starting, dna.Stage);
        Assert.Equal(3, dna.SignalCount);
        Assert.Null(dna.Eras);
        Assert.Equal(3, dna.Representative.Count); // liked/favorited titles are shown even this early
    }

    [Fact]
    public void Mature_profile_reflects_positive_and_negative_signals()
    {
        var dna = FilmDna.Calculate(Mature());

        Assert.Equal(TasteStage.Strong, dna.Stage);
        Assert.Equal("science-fiction", dna.TopGenres[0].Slug);
        Assert.Contains(dna.TopGenres, g => g.Slug == "thriller");
        Assert.DoesNotContain(dna.TopGenres, g => g.Slug is "romance" or "comedy");
        Assert.Equal("romance", dna.LessPreferred[0].Slug);
        Assert.Equal(1, dna.TopGenres.Sum(g => g.Share), 3);

        var eras = dna.Eras!.ToDictionary(e => e.Key, e => e.Share);
        Assert.True(eras["2010-2019"] > 0.5);
        Assert.Equal(0, eras["pre-1980"]);

        Assert.True(dna.Types!.Movie > dna.Types.TvShow);
        Assert.NotNull(dna.Runtimes);
        Assert.Null(dna.Ratings); // no explicit ratings exist
    }

    [Fact]
    public void Dislikes_reduce_a_genre_and_can_push_it_out()
    {
        var balanced = FilmDna.Calculate([.. Mature(), Input(Like, genres: [Comedy]), Input(Like, genres: [Comedy])]);
        var disliked = FilmDna.Calculate([.. Mature(), Input(Like, genres: [Comedy]), Input(Dislike, genres: [Comedy]), Input(Dislike, genres: [Comedy])]);

        Assert.True((balanced.TopGenres.FirstOrDefault(g => g.Slug == "comedy")?.Affinity ?? 0) > (disliked.LessPreferred.FirstOrDefault(g => g.Slug == "comedy")?.Affinity ?? 0));
        Assert.Contains(disliked.LessPreferred, g => g.Slug == "comedy");
    }

    [Fact]
    public void Zero_weight_signals_such_as_skips_change_nothing()
    {
        var baseline = Mature();
        var withNeutral = baseline.Append(Input(0, 1970, 200, genres: [Romance])).ToList();

        Assert.Equal(Json(FilmDna.Calculate(baseline)), Json(FilmDna.Calculate(withNeutral)));
    }

    [Fact]
    public void Result_is_deterministic_regardless_of_input_order()
    {
        var inputs = Mature();
        Assert.Equal(Json(FilmDna.Calculate(inputs)), Json(FilmDna.Calculate(Enumerable.Reverse(inputs).ToList())));
    }

    [Fact]
    public void Profile_agrees_with_the_recommendation_engine_on_the_strongest_genre()
    {
        var inputs = Mature();
        var engine = TasteProfileService.ToProfile(inputs);
        var strongest = engine.GenreAffinity.MaxBy(kv => kv.Value).Key;

        Assert.Equal(strongest, FilmDna.Calculate(inputs).TopGenres[0].Name);
    }

    [Fact]
    public void Runtime_and_rating_dimensions_need_enough_real_samples()
    {
        var fewRuntimes = FilmDna.Calculate([.. Enumerable.Range(0, 6).Select(_ => Input(Like, type: MediaType.TvShow, genres: [Drama])), Input(Like, genres: [Drama])]);
        Assert.Null(fewRuntimes.Runtimes);

        var rated = FilmDna.Calculate([.. Mature(), Input(Like, rating: 9, genres: [SciFi]), Input(Like, rating: 8, genres: [SciFi]), Input(Like, rating: 7, genres: [Drama])]);
        Assert.Equal(3, rated.Ratings!.RatedCount);
        Assert.Equal(8, rated.Ratings.AverageRating);
    }

    private static string Json(FilmDnaResult result) =>
        JsonSerializer.Serialize(result with { Representative = [.. result.Representative.Order()] });

    [Fact]
    public void Watchlist_interest_alone_does_not_raise_confidence()
    {
        var watchlistOnly = Enumerable.Range(0, 20).Select(_ => Input(0.5, genres: [Drama])).ToList();

        var dna = FilmDna.Calculate(watchlistOnly);

        Assert.Equal(TasteStage.Starting, dna.Stage);
        Assert.Equal(0, dna.SignalCount);
    }
}
