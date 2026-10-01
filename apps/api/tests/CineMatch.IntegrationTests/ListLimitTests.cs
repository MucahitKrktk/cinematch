using System.Net;
using CineMatch.Domain.Lists;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static CineMatch.IntegrationTests.Infrastructure.FakeCatalogProvider;

namespace CineMatch.IntegrationTests;

/// <summary>The item limit under concurrency; needs more titles than the development catalog, so it uses the scripted provider.</summary>
[Collection(CatalogCollection.Name)]
public sealed class ListLimitTests(CatalogApiFactory factory) : IAsyncLifetime
{
    private const string Url = "/api/v1/lists";
    private readonly HttpClient _client = factory.CreateApiClient();

    public async Task InitializeAsync()
    {
        factory.Provider.Reset();
        await factory.WithDbAsync(db => db.Database.ExecuteSqlRawAsync("TRUNCATE media, genres, people, catalog_sync_runs, users RESTART IDENTITY CASCADE"));
        const int pages = 27; // 540 titles
        factory.Provider.Pools.Add(new("bulk", pages));
        for (var page = 1; page <= pages; page++)
            factory.Provider.SetPage("bulk", page, pages, [.. Enumerable.Range((page - 1) * 20, 20).Select(n => Item(n))]);
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private Task<HttpResponseMessage> AddAsync(string token, Guid listId, Guid mediaId) =>
        _client.SendAuthorizedAsync(HttpMethod.Put, $"{Url}/{listId}/items/{mediaId}", token);

    private Task<int> CountAsync(Guid listId) => factory.WithDbAsync(db => db.UserListItems.CountAsync(i => i.ListId == listId));

    [Fact]
    public async Task Parallel_adds_never_take_a_list_past_its_limit()
    {
        var token = (await _client.RegisterSessionAsync()).Body.AccessToken;
        var list = await (await _client.SendAuthorizedAsync(HttpMethod.Post, Url, token, new { name = "Dolu" })).ReadAsync<ListSummaryBody>();
        const int free = 10;
        await factory.WithDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO user_list_items (list_id, media_id, added_at_utc) SELECT {list.Id}, id, now() FROM media ORDER BY id LIMIT {UserList.MaxItems - free}"));
        var listed = await factory.WithDbAsync(db => db.UserListItems.Where(i => i.ListId == list.Id).Select(i => i.MediaId).ToListAsync());
        var lastPosition = await factory.WithDbAsync(db => db.UserListItems.Where(i => i.ListId == list.Id).MaxAsync(i => i.Position));
        var candidates = await factory.WithDbAsync(db => db.Media.Where(m => !listed.Contains(m.Id)).OrderBy(m => m.Id).Select(m => m.Id).Take(40).ToListAsync());

        // 40 titles at once for 10 free places.
        var statuses = (await Task.WhenAll(candidates.Select(id => AddAsync(token, list.Id, id)))).Select(r => r.StatusCode).ToList();

        Assert.Equal(free, statuses.Count(s => s == HttpStatusCode.OK));
        Assert.Equal(candidates.Count - free, statuses.Count(s => s == HttpStatusCode.UnprocessableEntity));
        Assert.Equal(UserList.MaxItems, await CountAsync(list.Id));
        var added = await factory.WithDbAsync(db => db.UserListItems.Where(i => i.ListId == list.Id && !listed.Contains(i.MediaId)).Select(i => i.Position).ToListAsync());
        Assert.All(added, p => Assert.True(p > lastPosition)); // appended in order, after everything already there
        Assert.Equal(added.Count, added.Distinct().Count());

        // Full list: re-adding a title it holds stays idempotent (even many times at once); a new title is refused.
        var again = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => AddAsync(token, list.Id, listed[0])));
        Assert.All(again, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var change = await again[0].ReadAsync<ListChangeBody>();
        Assert.Equal((true, UserList.MaxItems), (change.InList, change.ItemCount));
        var refused = candidates.First(id => !listed.Contains(id) && statuses[candidates.IndexOf(id)] != HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await AddAsync(token, list.Id, refused)).StatusCode);

        // One place frees up: exactly one of several parallel adds takes it.
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAuthorizedAsync(HttpMethod.Delete, $"{Url}/{list.Id}/items/{listed[1]}", token)).StatusCode);
        var rush = (await Task.WhenAll(candidates.Where(id => statuses[candidates.IndexOf(id)] != HttpStatusCode.OK).Take(6).Select(id => AddAsync(token, list.Id, id))))
            .Select(r => r.StatusCode).ToList();
        Assert.Equal(1, rush.Count(s => s == HttpStatusCode.OK));
        Assert.Equal(UserList.MaxItems, await CountAsync(list.Id));
    }

    [Fact]
    public async Task Adds_to_different_lists_do_not_block_each_other_and_a_deleted_list_answers_404()
    {
        var token = (await _client.RegisterSessionAsync()).Body.AccessToken;
        var lists = new List<ListSummaryBody>();
        for (var i = 0; i < 4; i++) lists.Add(await (await _client.SendAuthorizedAsync(HttpMethod.Post, Url, token, new { name = $"L{i}" })).ReadAsync<ListSummaryBody>());
        var ids = await factory.WithDbAsync(db => db.Media.OrderBy(m => m.Id).Select(m => m.Id).Take(10).ToListAsync());

        var all = await Task.WhenAll(lists.SelectMany(l => ids.Select(id => AddAsync(token, l.Id, id))));
        Assert.All(all, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        foreach (var list in lists) Assert.Equal(ids.Count, await CountAsync(list.Id));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAuthorizedAsync(HttpMethod.Delete, $"{Url}/{lists[0].Id}", token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(token, lists[0].Id, ids[0])).StatusCode);
    }
}
