using System.Net;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record TrendItemBody(int Rank, CatalogMediaBody Media, double? ProviderScore, int? MatchPercent, bool InWatchlist);

public sealed record TrendPageBody(
    string Window, string Type, string? Source, DateTime? CapturedAtUtc, IReadOnlyList<TrendItemBody> Items,
    int Page, int PageSize, int TotalCount, bool HasMore, bool Personalized);

/// <summary>The development provider's stand-in lists: week = popularity, day = newest first.</summary>
[Collection(ApiCollection.Name)]
public sealed class TrendsTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<TrendPageBody> GetAsync(string query, string? token = null)
    {
        var url = "/api/v1/trends" + query;
        var response = token is null ? await _client.GetAsync(url) : await _client.SendAuthorizedAsync(HttpMethod.Get, url, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<TrendPageBody>();
    }

    [Fact]
    public async Task Guests_page_through_the_provider_list_in_rank_order_with_its_source()
    {
        var pages = new List<TrendPageBody>();
        for (var page = 1; ; page++)
        {
            pages.Add(await GetAsync($"?window=Week&page={page}&pageSize=12"));
            if (!pages[^1].HasMore) break;
        }

        var first = pages[0];
        Assert.Equal(("Week", "All", "development"), (first.Window, first.Type, first.Source));
        Assert.NotNull(first.CapturedAtUtc);
        Assert.False(first.Personalized);
        var items = pages.SelectMany(p => p.Items).ToList();
        Assert.Equal(first.TotalCount, items.Count);
        Assert.Equal(Enumerable.Range(1, items.Count), items.Select(i => i.Rank)); // dense, no gaps or repeats across pages
        Assert.Equal(items.Count, items.Select(i => i.Media.Id).Distinct().Count());
        Assert.All(items, i => Assert.Null(i.MatchPercent));
        Assert.All(items, i => Assert.False(i.InWatchlist));
        Assert.Equal(items.Select(i => i.ProviderScore), items.Select(i => i.ProviderScore).OrderDescending()); // provider order
        Assert.Contains(items, i => i.Media.Type == "Movie");
        Assert.Contains(items, i => i.Media.Type == "TvShow");
    }

    [Fact]
    public async Task Type_selects_the_provider_list_for_movies_or_series()
    {
        var movies = await GetAsync("?type=Movie&pageSize=48");
        var series = await GetAsync("?type=TvShow&pageSize=48");
        var all = await GetAsync("?pageSize=48");

        Assert.All(movies.Items, i => Assert.Equal("Movie", i.Media.Type));
        Assert.All(series.Items, i => Assert.Equal("TvShow", i.Media.Type));
        Assert.Equal(all.TotalCount, movies.TotalCount + series.TotalCount);
        Assert.Equal(1, movies.Items[0].Rank);
        Assert.Equal(1, series.Items[0].Rank);
    }

    [Fact]
    public async Task Day_and_week_are_separate_lists()
    {
        var day = await GetAsync("?window=Day&pageSize=48");
        var week = await GetAsync("?window=Week&pageSize=48");

        Assert.Equal("Day", day.Window);
        Assert.NotEqual(week.Items.Select(i => i.Media.Id), day.Items.Select(i => i.Media.Id));
        Assert.Equal(day.Items.Select(i => i.Media.Year), day.Items.Select(i => i.Media.Year).OrderDescending());
    }

    [Fact]
    public async Task Members_get_match_and_watchlist_without_changing_the_provider_order()
    {
        var token = (await _client.RegisterSessionAsync()).Body.AccessToken;
        var guest = await GetAsync("?pageSize=10");
        var added = guest.Items[2].Media.Id;
        await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", token, new { mediaId = added, action = "WatchlistAdd", source = "Trends" });

        var member = await GetAsync("?pageSize=10", token);

        Assert.True(member.Personalized);
        Assert.Equal(guest.Items.Select(i => (i.Rank, i.Media.Id)), member.Items.Select(i => (i.Rank, i.Media.Id)));
        Assert.All(member.Items, i => Assert.InRange(i.MatchPercent!.Value, 1, 99));
        Assert.Equal([added], member.Items.Where(i => i.InWatchlist).Select(i => i.Media.Id));
    }

    [Theory]
    [InlineData("?window=Month")]
    [InlineData("?type=Person")]
    [InlineData("?page=0")]
    [InlineData("?pageSize=49")]
    public async Task Invalid_queries_are_rejected(string query)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/v1/trends" + query)).StatusCode);
    }

    [Fact]
    public async Task A_page_beyond_the_list_is_empty_but_keeps_the_source()
    {
        var total = await factory.WithDbAsync(db => db.MediaTrends.CountAsync(t => t.Window == Domain.Catalog.TrendWindow.Week && t.Scope == Domain.Catalog.TrendScope.All));
        var beyond = await GetAsync($"?page=50&pageSize=48");

        Assert.Empty(beyond.Items);
        Assert.False(beyond.HasMore);
        Assert.Equal(total, beyond.TotalCount);
        Assert.Equal("development", beyond.Source);
    }
}
