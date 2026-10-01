using System.Net;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record ListSummaryBody(
    Guid Id, string Name, string? Description, int ItemCount, IReadOnlyList<string> PreviewPosters,
    DateTime CreatedAtUtc, DateTime UpdatedAtUtc, bool? ContainsMedia);

public sealed record ListPageBody(IReadOnlyList<ListSummaryBody> Items, int Page, int PageSize, int TotalCount, bool HasMore);

public sealed record ListItemBody(CatalogMediaBody Media, int? MatchPercent, DateTime AddedAtUtc);

public sealed record ListDetailBody(ListSummaryBody List, IReadOnlyList<ListItemBody> Items, int Page, int PageSize, int TotalCount, bool HasMore);

public sealed record ListChangeBody(Guid ListId, Guid MediaId, bool InList, int ItemCount, DateTime UpdatedAtUtc);

[Collection(ApiCollection.Name)]
public sealed class ListsTests(ApiFactory factory)
{
    private const string Url = "/api/v1/lists";
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<string> NewUserAsync() => (await _client.RegisterSessionAsync()).Body.AccessToken;

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string token, object? body = null) =>
        _client.SendAuthorizedAsync(method, url, token, body);

    private async Task<ListSummaryBody> CreateAsync(string token, string name = "Hafta sonu izleyeceklerim", string? description = null)
    {
        var response = await SendAsync(HttpMethod.Post, Url, token, new { name, description });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<ListSummaryBody>();
    }

    private async Task<ListDetailBody> DetailAsync(string token, Guid listId, string query = "")
    {
        var response = await SendAsync(HttpMethod.Get, $"{Url}/{listId}{query}", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<ListDetailBody>();
    }

    private async Task<ListChangeBody> AddAsync(string token, Guid listId, Guid mediaId)
    {
        var response = await SendAsync(HttpMethod.Put, $"{Url}/{listId}/items/{mediaId}", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<ListChangeBody>();
    }

    private Task<List<Guid>> MediaIdsAsync(int count) =>
        factory.WithDbAsync(db => db.Media.OrderByDescending(m => m.Popularity).ThenBy(m => m.Id).Select(m => m.Id).Take(count).ToListAsync());

    [Fact]
    public async Task A_list_is_created_edited_read_and_deleted_by_its_owner()
    {
        var token = await NewUserAsync();

        var created = await SendAsync(HttpMethod.Post, Url, token, new { name = "  Nolan  ", description = "  Zamanla oynayanlar  " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var list = await created.ReadAsync<ListSummaryBody>();
        Assert.Equal(("Nolan", "Zamanla oynayanlar", 0), (list.Name, list.Description, list.ItemCount));
        Assert.Empty(list.PreviewPosters);
        Assert.EndsWith($"/api/v1/lists/{list.Id}", created.Headers.Location!.ToString());

        var empty = await DetailAsync(token, list.Id);
        Assert.Empty(empty.Items);
        Assert.Equal(0, empty.TotalCount);
        Assert.False(empty.HasMore);

        var renamed = await SendAsync(HttpMethod.Put, $"{Url}/{list.Id}", token, new { name = "Christopher Nolan", description = "   " });
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        var edited = await renamed.ReadAsync<ListSummaryBody>();
        Assert.Equal(("Christopher Nolan", (string?)null), (edited.Name, edited.Description)); // blank description clears it
        Assert.True(edited.UpdatedAtUtc >= list.UpdatedAtUtc);

        var mine = await (await SendAsync(HttpMethod.Get, Url, token)).ReadAsync<ListPageBody>();
        Assert.Equal([list.Id], mine.Items.Select(l => l.Id));

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, $"{Url}/{list.Id}", token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"{Url}/{list.Id}", token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Delete, $"{Url}/{list.Id}", token)).StatusCode);
        Assert.Empty((await (await SendAsync(HttpMethod.Get, Url, token)).ReadAsync<ListPageBody>()).Items);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task A_list_needs_a_name(string? name)
    {
        var token = await NewUserAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, Url, token, new { name })).StatusCode);
    }

    [Fact]
    public async Task Overlong_names_descriptions_and_bad_paging_are_rejected()
    {
        var token = await NewUserAsync();
        var list = await CreateAsync(token);

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, Url, token, new { name = new string('a', 81) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, Url, token, new { name = "Ok", description = new string('a', 301) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Put, $"{Url}/{list.Id}", token, new { name = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, $"{Url}?pageSize=0", token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, $"{Url}?pageSize=101", token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, $"{Url}/{list.Id}?pageSize=61", token)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(HttpMethod.Post, Url, token, new { name = new string('a', 80), description = new string('b', 300) })).StatusCode);
    }

    [Fact]
    public async Task Lists_are_private_someone_elses_list_is_indistinguishable_from_a_missing_one()
    {
        var owner = await NewUserAsync();
        var intruder = await NewUserAsync();
        var list = await CreateAsync(owner, "Özel", "gizli");
        var mediaId = (await MediaIdsAsync(2))[0];
        await AddAsync(owner, list.Id, mediaId);
        var missing = Guid.NewGuid();

        foreach (var id in new[] { list.Id, missing })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"{Url}/{id}", intruder)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Put, $"{Url}/{id}", intruder, new { name = "hacked" })).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Put, $"{Url}/{id}/items/{(await MediaIdsAsync(2))[1]}", intruder)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Delete, $"{Url}/{id}/items/{mediaId}", intruder)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Delete, $"{Url}/{id}", intruder)).StatusCode);
        }
        var notFound = await (await SendAsync(HttpMethod.Get, $"{Url}/{list.Id}", intruder)).Content.ReadAsStringAsync();
        Assert.DoesNotContain("gizli", notFound);
        Assert.Empty((await (await SendAsync(HttpMethod.Get, $"{Url}?mediaId={mediaId}", intruder)).ReadAsync<ListPageBody>()).Items);

        var untouched = await DetailAsync(owner, list.Id);
        Assert.Equal(("Özel", 1), (untouched.List.Name, untouched.TotalCount));

        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PutAsync($"{Url}/{list.Id}/items/{mediaId}", null)).StatusCode);
    }

    [Fact]
    public async Task Titles_keep_the_order_they_were_added_in_and_a_duplicate_add_changes_nothing()
    {
        var token = await NewUserAsync();
        var list = await CreateAsync(token);
        var ids = await MediaIdsAsync(6);
        var order = new[] { ids[3], ids[0], ids[5], ids[1], ids[4] };
        foreach (var id in order) await AddAsync(token, list.Id, id);

        var again = await AddAsync(token, list.Id, ids[0]);
        Assert.Equal((true, 5), (again.InList, again.ItemCount));

        var detail = await DetailAsync(token, list.Id);
        Assert.Equal(order, detail.Items.Select(i => i.Media.Id));
        Assert.Equal(4, detail.List.PreviewPosters.Count); // the first four, in list order
        Assert.All(detail.Items, i => Assert.InRange(i.MatchPercent!.Value, 1, 99));
        Assert.Equal(5, await factory.WithDbAsync(db => db.UserListItems.CountAsync(i => i.ListId == list.Id)));

        var removed = await (await SendAsync(HttpMethod.Delete, $"{Url}/{list.Id}/items/{ids[5]}", token)).ReadAsync<ListChangeBody>();
        Assert.Equal((false, 4), (removed.InList, removed.ItemCount));
        var removedAgain = await (await SendAsync(HttpMethod.Delete, $"{Url}/{list.Id}/items/{ids[5]}", token)).ReadAsync<ListChangeBody>();
        Assert.Equal((false, 4), (removedAgain.InList, removedAgain.ItemCount));
        Assert.Equal([ids[3], ids[0], ids[1], ids[4]], (await DetailAsync(token, list.Id)).Items.Select(i => i.Media.Id));

        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Put, $"{Url}/{list.Id}/items/{Guid.NewGuid()}", token)).StatusCode);
    }

    [Fact]
    public async Task Lists_stay_separate_from_the_watchlist_and_taste_signals()
    {
        var token = await NewUserAsync();
        var session = await (await SendAsync(HttpMethod.Get, "/api/v1/auth/me", token)).ReadAsync<UserBody>();
        var first = await CreateAsync(token, "Bir");
        var second = await CreateAsync(token, "İki");
        var mediaId = (await MediaIdsAsync(1))[0];

        await AddAsync(token, first.Id, mediaId);
        await AddAsync(token, second.Id, mediaId); // one title, several lists

        var picker = await (await SendAsync(HttpMethod.Get, $"{Url}?mediaId={mediaId}&pageSize=100", token)).ReadAsync<ListPageBody>();
        Assert.All(picker.Items, l => Assert.True(l.ContainsMedia));
        Assert.Null((await (await SendAsync(HttpMethod.Get, Url, token)).ReadAsync<ListPageBody>()).Items[0].ContainsMedia);

        Assert.False(await factory.WithDbAsync(db => db.UserMediaInteractions.AnyAsync(i => i.UserId == session.Id)));
        Assert.False(await factory.WithDbAsync(db => db.InteractionEvents.AnyAsync(e => e.UserId == session.Id)));
        var library = await SendAsync(HttpMethod.Get, "/api/v1/library?view=Watchlist", token);
        Assert.Contains("\"totalCount\":0", await library.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Parallel_adds_of_one_title_make_one_entry_and_of_many_titles_keep_every_one_in_order()
    {
        var token = await NewUserAsync();
        var list = await CreateAsync(token);
        var ids = await MediaIdsAsync(10);

        // Double/triple clicks: the same title many times at once.
        var same = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => SendAsync(HttpMethod.Put, $"{Url}/{list.Id}/items/{ids[0]}", token)));
        Assert.All(same, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, await factory.WithDbAsync(db => db.UserListItems.CountAsync(i => i.ListId == list.Id)));

        // Several tabs adding different titles at once, plus a rename in between.
        var adds = ids.Skip(1).Select(id => SendAsync(HttpMethod.Put, $"{Url}/{list.Id}/items/{id}", token)).ToList();
        var rename = SendAsync(HttpMethod.Put, $"{Url}/{list.Id}", token, new { name = "Yeniden adlandırıldı" });
        var results = await Task.WhenAll([.. adds, rename]);
        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        var positions = await factory.WithDbAsync(db => db.UserListItems.Where(i => i.ListId == list.Id).Select(i => i.Position).ToListAsync());
        Assert.Equal(10, positions.Count);
        Assert.Equal(10, positions.Distinct().Count());
        var detail = await DetailAsync(token, list.Id);
        Assert.Equal(("Yeniden adlandırıldı", 10), (detail.List.Name, detail.TotalCount));
    }

    [Fact]
    public async Task Many_lists_and_titles_page_without_gaps_and_the_latest_change_comes_first()
    {
        var token = await NewUserAsync();
        var created = new List<ListSummaryBody>();
        for (var i = 0; i < 12; i++) created.Add(await CreateAsync(token, $"Liste {i}"));

        var seen = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var body = await (await SendAsync(HttpMethod.Get, $"{Url}?page={page}&pageSize=5", token)).ReadAsync<ListPageBody>();
            Assert.Equal(12, body.TotalCount);
            Assert.Equal(page < 3, body.HasMore);
            seen.AddRange(body.Items.Select(l => l.Id));
        }
        Assert.Equal(created.Select(l => l.Id).OrderBy(id => id), seen.OrderBy(id => id));

        // Adding a title touches the list: it moves to the top.
        var oldest = created[0];
        await AddAsync(token, oldest.Id, (await MediaIdsAsync(1))[0]);
        Assert.Equal(oldest.Id, (await (await SendAsync(HttpMethod.Get, $"{Url}?pageSize=1", token)).ReadAsync<ListPageBody>()).Items[0].Id);

        // Items page in list order across pages.
        var big = await CreateAsync(token, "Kalabalık");
        var ids = await MediaIdsAsync(25);
        foreach (var id in ids) await AddAsync(token, big.Id, id);
        var items = new List<Guid>();
        for (var page = 1; page <= 3; page++) items.AddRange((await DetailAsync(token, big.Id, $"?page={page}&pageSize=10")).Items.Select(i => i.Media.Id));
        Assert.Equal(ids, items);
    }

    [Fact]
    public async Task A_user_can_have_at_most_the_list_limit()
    {
        var token = await NewUserAsync();
        for (var i = 0; i < Application.Lists.UserListService.MaxListsPerUser; i++)
            Assert.Equal(HttpStatusCode.Created, (await SendAsync(HttpMethod.Post, Url, token, new { name = $"L{i}" })).StatusCode);

        var over = await SendAsync(HttpMethod.Post, Url, token, new { name = "One too many" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, over.StatusCode);
        var all = await (await SendAsync(HttpMethod.Get, $"{Url}?pageSize=100", token)).ReadAsync<ListPageBody>();
        Assert.Equal((100, false), (all.Items.Count, all.HasMore));
    }

    [Fact]
    public async Task Deleting_a_list_removes_its_entries_but_never_the_titles()
    {
        var token = await NewUserAsync();
        var list = await CreateAsync(token);
        var ids = await MediaIdsAsync(3);
        foreach (var id in ids) await AddAsync(token, list.Id, id);
        var mediaCount = await factory.WithDbAsync(db => db.Media.CountAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, $"{Url}/{list.Id}", token)).StatusCode);

        Assert.Equal(0, await factory.WithDbAsync(db => db.UserListItems.CountAsync(i => i.ListId == list.Id)));
        Assert.Equal(mediaCount, await factory.WithDbAsync(db => db.Media.CountAsync()));
    }
}
