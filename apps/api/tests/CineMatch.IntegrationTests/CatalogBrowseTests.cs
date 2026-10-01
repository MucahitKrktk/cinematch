using System.Net;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record RatingBody(string Source, decimal Value);

public sealed record CatalogMediaBody(Guid Id, string Type, string Title, int? Year, int? RuntimeMinutes, IReadOnlyList<string> Genres, RatingBody? Rating, string? PosterSmallUrl);

public sealed record CatalogItemBody(CatalogMediaBody Media, int? MatchPercent);

public sealed record PersonBody(Guid Id, string Name, IReadOnlyList<string> KnownFor, int Credits);

public sealed record CatalogPageBody(IReadOnlyList<CatalogItemBody> Items, int Page, int PageSize, int TotalCount, bool HasMore, string Sort, bool Personalized, PersonBody? Person);

public sealed record SearchBody(IReadOnlyList<CatalogItemBody> Media, IReadOnlyList<PersonBody> People);

public sealed record FacetBody(string Value, string Label, int Count);

public sealed record FacetsBody(IReadOnlyList<FacetBody> Genres);

[Collection(ApiCollection.Name)]
public sealed class CatalogBrowseTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<CatalogPageBody> CatalogAsync(string query, string? token = null)
    {
        var response = token is null
            ? await _client.GetAsync("/api/v1/catalog" + query)
            : await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/catalog" + query, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<CatalogPageBody>();
    }

    private async Task<SearchBody> SearchAsync(string q) => await (await _client.GetAsync($"/api/v1/search?q={Uri.EscapeDataString(q)}")).ReadAsync<SearchBody>();

    [Theory]
    [InlineData("interstellar", "Interstellar")]
    [InlineData("INTERSTELLAR", "Interstellar")]
    [InlineData("inter", "Interstellar")] // partial / prefix
    [InlineData("yıldızlararası", "Interstellar")] // Turkish localized title
    [InlineData("yildizlararasi", "Interstellar")] // typed without Turkish characters
    [InlineData("shogun", "Shōgun")] // diacritics
    [InlineData("dune part", "Dune: Part Two")] // several words
    public async Task Search_tolerates_case_turkish_characters_and_partial_titles(string q, string expected) =>
        Assert.Equal(expected, (await SearchAsync(q)).Media.First().Media.Title);

    [Fact]
    public async Task Search_finds_tv_shows_and_people_with_known_titles()
    {
        var tv = await CatalogAsync("?q=dark&type=TvShow");
        Assert.Equal("Dark", Assert.Single(tv.Items).Media.Title);

        var people = (await SearchAsync("nolan")).People;
        var nolan = Assert.Single(people, p => p.Name == "Christopher Nolan");
        Assert.Contains("Interstellar", nolan.KnownFor);
        Assert.Equal(2, nolan.Credits); // Interstellar, Oppenheimer

        Assert.Contains((await SearchAsync("villen")).People, p => p.Name == "Denis Villeneuve");
        var tooShort = await SearchAsync("a"); // below the minimum length
        Assert.Empty(tooShort.Media);
        Assert.Empty(tooShort.People);
        Assert.Empty((await SearchAsync("zzqqxx")).Media);
    }

    [Fact]
    public async Task Person_filter_returns_that_persons_titles()
    {
        var villeneuve = (await SearchAsync("denis villeneuve")).People.Single();

        var page = await CatalogAsync($"?person={villeneuve.Id}&pageSize=48");

        Assert.Equal("Denis Villeneuve", page.Person!.Name);
        Assert.Equal(villeneuve.Credits, page.TotalCount);
        Assert.Contains(page.Items, i => i.Media.Title == "Arrival");
        Assert.DoesNotContain(page.Items, i => i.Media.Title == "Interstellar");
    }

    [Fact]
    public async Task Combined_filters_are_all_applied()
    {
        var page = await CatalogAsync("?type=Movie&genre=science-fiction&yearFrom=2014&yearTo=2021&rating=7.6&pageSize=48");

        Assert.NotEmpty(page.Items);
        Assert.All(page.Items, i =>
        {
            Assert.Equal("Movie", i.Media.Type);
            Assert.Contains("Bilim Kurgu", i.Media.Genres);
            Assert.InRange(i.Media.Year!.Value, 2014, 2021);
            Assert.True(i.Media.Rating!.Value >= 7.6m);
        });

        var runtime = await CatalogAsync("?runtimeMin=100&runtimeMax=130&pageSize=48");
        Assert.All(runtime.Items, i => Assert.InRange(i.Media.RuntimeMinutes!.Value, 100, 130));

        var mood = await CatalogAsync("?mood=romantic&pageSize=48");
        Assert.All(mood.Items, i => Assert.Contains("Romantik", i.Media.Genres));
    }

    [Fact]
    public async Task Sorting_is_correct_and_pagination_is_stable_without_duplicates()
    {
        var rating = await CatalogAsync("?sort=Rating&pageSize=48");
        var values = rating.Items.Select(i => i.Media.Rating?.Value ?? 0).ToList();
        Assert.Equal(values.OrderByDescending(v => v), values);

        var newest = await CatalogAsync("?sort=Newest&pageSize=48");
        var years = newest.Items.Select(i => i.Media.Year ?? 0).ToList();
        Assert.Equal(years.OrderByDescending(y => y), years);

        var seen = new List<Guid>();
        CatalogPageBody page;
        var number = 1;
        do
        {
            page = await CatalogAsync($"?sort=Popularity&pageSize=7&page={number++}");
            seen.AddRange(page.Items.Select(i => i.Media.Id));
        }
        while (page.HasMore);
        Assert.Equal(page.TotalCount, seen.Count);
        Assert.Equal(seen.Count, seen.Distinct().Count());
        Assert.Equal(seen, (await CatalogAsync("?sort=Popularity&pageSize=48")).Items.Select(i => i.Media.Id));
    }

    [Fact]
    public async Task Personal_sort_is_real_for_members_and_never_faked_for_guests()
    {
        var guest = await CatalogAsync("?sort=Match");
        Assert.Equal(("Popularity", false), (guest.Sort, guest.Personalized));
        Assert.All(guest.Items, i => Assert.Null(i.MatchPercent));

        var (session, _) = await _client.RegisterSessionAsync();
        var token = session.AccessToken;
        var catalog = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/onboarding/catalog", token)).ReadAsync<List<MediaBody>>();
        await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/onboarding/complete", token,
            new { selections = catalog.Take(3).Select(m => new { mediaId = m.Id, preference = "Like" }) });

        var personal = await CatalogAsync("?collection=for-you&pageSize=48", token);
        Assert.Equal(("Match", true), (personal.Sort, personal.Personalized));
        var matches = personal.Items.Select(i => i.MatchPercent!.Value).ToList();
        Assert.Equal(matches.OrderByDescending(m => m), matches);

        // Same engine, same ceiling: the percentages agree with Home.
        var home = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token)).ReadAsync<HomeBody>();
        foreach (var recommendation in home.Recommendations.Take(3))
            Assert.Equal(recommendation.MatchPercent, personal.Items.Single(i => i.Media.Id == recommendation.Media.Id).MatchPercent);
    }

    [Fact]
    public async Task Collections_are_backed_by_real_data()
    {
        var topRated = await CatalogAsync("?collection=top-rated&pageSize=48");
        Assert.All(topRated.Items, i => Assert.True(i.Media.Rating!.Value >= 7.5m));

        var shortFilms = await CatalogAsync("?collection=short&pageSize=48");
        Assert.NotEmpty(shortFilms.Items);
        Assert.All(shortFilms.Items, i => Assert.True(i.Media.Type == "Movie" && i.Media.RuntimeMinutes <= 90));

        var average = await factory.WithDbAsync(db => db.Media.AverageAsync(m => m.Popularity));
        var gems = await CatalogAsync("?collection=hidden-gems&pageSize=48");
        var gemIds = gems.Items.Select(i => i.Media.Id).ToList();
        Assert.All(await factory.WithDbAsync(db => db.Media.Where(m => gemIds.Contains(m.Id)).Select(m => m.Popularity).ToListAsync()), p => Assert.True(p < average));

        // The development catalog has nothing released in the last year: an honest empty result.
        Assert.Equal(0, (await CatalogAsync("?collection=new")).TotalCount);
    }

    [Theory]
    [InlineData("?yearFrom=3000")]
    [InlineData("?pageSize=500")]
    [InlineData("?genre=BAD!")]
    [InlineData("?collection=award-winners")]
    [InlineData("?mood=sleepy")]
    [InlineData("?type=Anime")]
    public async Task Invalid_parameters_return_400(string query) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/v1/catalog" + query)).StatusCode);

    [Fact]
    public async Task Facets_list_genres_with_counts()
    {
        var response = await _client.GetAsync("/api/v1/catalog/facets");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var facets = await response.ReadAsync<FacetsBody>();

        var drama = Assert.Single(facets.Genres, g => g.Value == "drama");
        Assert.Equal("Dram", drama.Label);
        Assert.True(drama.Count > 10);
    }
}
