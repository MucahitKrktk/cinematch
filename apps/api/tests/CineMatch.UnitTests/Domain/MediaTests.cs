using CineMatch.Domain.Catalog;

namespace CineMatch.UnitTests.Domain;

public sealed class MediaTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static Media CreateMedia() =>
        Media.Create(Metadata("Arrival"), complete: false, Now);

    private static MediaMetadata Metadata(string title, string? tagline = null, int? runtime = null, string? poster = "/p.jpg") =>
        new(MediaType.Movie, title, title, null, "Overview", tagline, new DateOnly(2016, 11, 11), null, runtime, "en", ["US"], poster, "/b.jpg", 10, false, null);

    [Fact]
    public void Replacing_genres_keeps_existing_rows_and_updates_order()
    {
        var media = CreateMedia();
        var drama = Genre.Create("drama", "Dram");
        var scifi = Genre.Create("science-fiction", "Bilim Kurgu");
        var mystery = Genre.Create("mystery", "Gizem");
        media.ReplaceGenres([drama, scifi]);
        var originalDrama = media.Genres.Single(g => g.GenreId == drama.Id);

        media.ReplaceGenres([scifi, drama, mystery]);

        Assert.Same(originalDrama, media.Genres.Single(g => g.GenreId == drama.Id));
        Assert.Equal(["science-fiction", "drama", "mystery"], media.Genres.OrderBy(g => g.Position).Select(g => g.Genre.Slug));
    }

    [Fact]
    public void Upserting_a_rating_updates_the_existing_source()
    {
        var media = CreateMedia();

        media.UpsertRating("TMDB", 7.5m, 100, Now);
        media.UpsertRating("TMDB", 7.9m, 200, Now);

        var rating = Assert.Single(media.Ratings);
        Assert.Equal(7.9m, rating.Value);
    }

    [Fact]
    public void A_listing_does_not_put_a_non_latin_name_back_over_the_readable_enriched_title()
    {
        var media = CreateMedia();
        media.ApplyMetadata(Metadata("Mob Psycho 100"), complete: true, Now);

        media.ApplyMetadata(Metadata("モブサイコ100"), complete: false, Now.AddDays(1));
        Assert.Equal("Mob Psycho 100", media.Title);

        media.ApplyMetadata(Metadata("Mob Psycho 100 II"), complete: false, Now.AddDays(2)); // readable names still update
        Assert.Equal("Mob Psycho 100 II", media.Title);
    }

    [Fact]
    public void Partial_discovery_data_never_erases_enriched_details()
    {
        var media = CreateMedia();
        media.ApplyMetadata(Metadata("Arrival", tagline: "Why are they here?", runtime: 116), complete: true, Now);
        Assert.Equal(Now, media.DetailsSyncedAtUtc);

        media.ApplyMetadata(Metadata("Arrival (2016)", poster: null) with { Popularity = 42 }, complete: false, Now.AddDays(1));

        Assert.Equal("Arrival (2016)", media.Title);
        Assert.Equal(42, media.Popularity);
        Assert.Equal("Why are they here?", media.Tagline);
        Assert.Equal(116, media.RuntimeMinutes);
        Assert.Equal("/p.jpg", media.PosterPath);
        Assert.Equal(2016, media.ReleaseYear);
        Assert.Equal(Now, media.DetailsSyncedAtUtc); // still the enrichment time
    }

    [Fact]
    public void Enrichment_requests_are_idempotent_and_cleared_by_complete_details()
    {
        var media = CreateMedia();
        media.RequestEnrichment(Now);
        media.RequestEnrichment(Now.AddHours(1));
        Assert.Equal(Now, media.EnrichmentRequestedAtUtc);

        media.ApplyMetadata(Metadata("Arrival"), complete: true, Now.AddHours(2));

        Assert.Null(media.EnrichmentRequestedAtUtc);
    }

    [Fact]
    public void Over_long_provider_text_is_clipped_to_fit_its_column()
    {
        var media = Media.Create(Metadata(new string('T', 400), tagline: new string('s', 600)), complete: true, Now);
        var voices = string.Join(" / ", Enumerable.Range(1, 60).Select(i => $"Voice {i}"));
        var person = Person.Create("tmdb", "1", new string('N', 250), null);
        media.ReplaceCredits([(person, CreditRole.Cast, voices)]);

        Assert.Equal(Media.MaxTitleLength, media.Title.Length);
        Assert.EndsWith("…", media.Title);
        Assert.Equal(Media.MaxTaglineLength, media.Tagline!.Length);
        Assert.InRange(media.Credits.Single().Character!.Length, MediaCredit.MaxCharacterLength - 2, MediaCredit.MaxCharacterLength);
        Assert.Equal(Person.MaxNameLength, person.Name.Length);
    }

    [Fact]
    public void Clipping_never_splits_an_emoji_and_leaves_short_text_alone()
    {
        Assert.Equal("Arrival", CineMatch.Domain.Common.TextLimit.Clip("  Arrival ", 300));
        Assert.Null(CineMatch.Domain.Common.TextLimit.Clip(null, 10));
        var clipped = CineMatch.Domain.Common.TextLimit.Clip("abcd😀efgh", 6)!;
        Assert.Equal("abcd…", clipped);
    }
}
