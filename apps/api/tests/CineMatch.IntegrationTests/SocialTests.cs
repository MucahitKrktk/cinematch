using System.Net;
using System.Net.Http.Json;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record UserCardBody(Guid Id, string DisplayName, int FollowerCount, bool IsFollowing);

public sealed record UserPageBody(IReadOnlyList<UserCardBody> Items, int Page, int PageSize, int TotalCount, bool HasMore);

public sealed record FollowingPageBody(IReadOnlyList<UserCardBody> Items, int Page, int PageSize, int TotalCount, bool HasMore, int FollowerCount, int FollowingCount);

public sealed record PublicGenreBody(string Slug, string Name, double Share);

public sealed record PublicTasteBody(string Stage, IReadOnlyList<PublicGenreBody> TopGenres, TypeShareBody? Types, string? FavoriteEra);

public sealed record TypeShareBody(double Movie, double TvShow);

public sealed record PublicProfileBody(Guid Id, string DisplayName, int FollowerCount, int FollowingCount, bool IsFollowing, bool IsSelf, PublicTasteBody? Taste);

public sealed record FollowStateBody(Guid UserId, bool IsFollowing, int FollowerCount);

[Collection(ApiCollection.Name)]
public sealed class SocialTests(ApiFactory factory)
{
    private const string Url = "/api/v1/users";
    private readonly HttpClient _client = factory.CreateApiClient();

    /// <summary>Letters only, so names stay searchable and unique within the shared test database.</summary>
    private static string Tag() => new(Guid.NewGuid().ToString("N").Select(c => (char)('a' + c % 26)).Take(8).ToArray());

    private async Task<(string Token, Guid Id, string Email)> MemberAsync(string displayName)
    {
        var email = AuthClient.NewEmail();
        var response = await _client.PostAsJsonAsync("/api/v1/auth/register", new { email, displayName, password = "Passw0rd!" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadAsync<AuthBody>();
        return (body.AccessToken, body.User.Id, email);
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string token) => _client.SendAuthorizedAsync(method, url, token);

    private async Task<T> GetAsync<T>(string url, string token)
    {
        var response = await SendAsync(HttpMethod.Get, url, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<T>();
    }

    private Task<int> RowsAsync(Guid follower, Guid followee) =>
        factory.WithDbAsync(db => db.UserFollows.CountAsync(f => f.FollowerId == follower && f.FolloweeId == followee));

    [Fact]
    public async Task Follow_and_unfollow_are_idempotent_and_counted()
    {
        var tag = Tag();
        var me = await MemberAsync($"Ben {tag}");
        var other = await MemberAsync($"Diğer {tag}");

        for (var i = 0; i < 2; i++)
        {
            var followed = await (await SendAsync(HttpMethod.Put, $"{Url}/{other.Id}/follow", me.Token)).ReadAsync<FollowStateBody>();
            Assert.Equal((other.Id, true, 1), (followed.UserId, followed.IsFollowing, followed.FollowerCount));
        }
        Assert.Equal(1, await RowsAsync(me.Id, other.Id));

        var profile = await GetAsync<PublicProfileBody>($"{Url}/{other.Id}", me.Token);
        Assert.Equal((1, 0, true, false), (profile.FollowerCount, profile.FollowingCount, profile.IsFollowing, profile.IsSelf));
        var mine = await GetAsync<FollowingPageBody>($"{Url}/me/following", me.Token);
        Assert.Equal((1, 0), (mine.FollowingCount, mine.FollowerCount));
        Assert.Equal([other.Id], mine.Items.Select(u => u.Id));
        Assert.Equal(1, (await GetAsync<FollowingPageBody>($"{Url}/me/following", other.Token)).FollowerCount);

        for (var i = 0; i < 2; i++)
        {
            var unfollowed = await (await SendAsync(HttpMethod.Delete, $"{Url}/{other.Id}/follow", me.Token)).ReadAsync<FollowStateBody>();
            Assert.Equal((false, 0), (unfollowed.IsFollowing, unfollowed.FollowerCount));
        }
        Assert.Equal(0, await RowsAsync(me.Id, other.Id));
    }

    [Fact]
    public async Task Nobody_can_follow_themselves()
    {
        var me = await MemberAsync($"Kendim {Tag()}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SendAsync(HttpMethod.Put, $"{Url}/{me.Id}/follow", me.Token)).StatusCode);
        Assert.Equal(0, await RowsAsync(me.Id, me.Id));
        var self = await GetAsync<PublicProfileBody>($"{Url}/{me.Id}", me.Token);
        Assert.True(self.IsSelf);
        Assert.False(self.IsFollowing);
        // The database refuses it too, whatever the code path.
        var refused = await Assert.ThrowsAnyAsync<Exception>(() => factory.WithDbAsync(db =>
            db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO user_follows (follower_id, followee_id, created_at_utc) VALUES ({me.Id}, {me.Id}, now())")));
        Assert.Contains("ck_user_follows_not_self", refused.Message);
    }

    [Fact]
    public async Task Parallel_follows_and_unfollows_never_duplicate_or_fail()
    {
        var tag = Tag();
        var me = await MemberAsync($"Hızlı {tag}");
        var other = await MemberAsync($"Hedef {tag}");

        var follows = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => SendAsync(HttpMethod.Put, $"{Url}/{other.Id}/follow", me.Token)));
        Assert.All(follows, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, await RowsAsync(me.Id, other.Id));

        var unfollows = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => SendAsync(HttpMethod.Delete, $"{Url}/{other.Id}/follow", me.Token)));
        Assert.All(unfollows, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(0, await RowsAsync(me.Id, other.Id));

        // Mixed double taps: whatever the order, every call succeeds and at most one row exists. Repeated, because the
        // interleaving that once broke it (a follow saved, then unfollowed by a parallel request before it returned) is rare.
        for (var round = 0; round < 40; round++)
        {
            var mixed = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => SendAsync(i % 2 == 0 ? HttpMethod.Put : HttpMethod.Delete, $"{Url}/{other.Id}/follow", me.Token)));
            Assert.All(mixed, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            Assert.InRange(await RowsAsync(me.Id, other.Id), 0, 1);
        }
    }

    [Fact]
    public async Task Unknown_users_are_404_and_everything_needs_a_session()
    {
        var me = await MemberAsync($"Arayan {Tag()}");
        var missing = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"{Url}/{missing}", me.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Put, $"{Url}/{missing}/follow", me.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Delete, $"{Url}/{missing}/follow", me.Token)).StatusCode);

        foreach (var url in new[] { $"{Url}?q=ab", $"{Url}/me/following", $"{Url}/{me.Id}" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PutAsync($"{Url}/{me.Id}/follow", null)).StatusCode);
    }

    [Fact]
    public async Task Responses_never_carry_private_data()
    {
        var tag = Tag();
        var me = await MemberAsync($"Gözlemci {tag}");
        var target = await MemberAsync($"Sinefil {tag}");
        // A mature taste: likes across genres, one favourite and a rating.
        var liked = await factory.WithDbAsync(db => db.Media.OrderBy(m => m.Id).Select(m => new { m.Id, m.Title }).Take(14).ToListAsync());
        foreach (var media in liked)
            await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", target.Token, new { mediaId = media.Id, action = "Like", source = "Detail" });
        await SendAsync(HttpMethod.Put, $"{Url}/{target.Id}/follow", me.Token);

        var responses = new[]
        {
            await (await SendAsync(HttpMethod.Get, $"{Url}/{target.Id}", me.Token)).Content.ReadAsStringAsync(),
            await (await SendAsync(HttpMethod.Get, $"{Url}?q={tag}", me.Token)).Content.ReadAsStringAsync(),
            await (await SendAsync(HttpMethod.Get, $"{Url}/me/following", me.Token)).Content.ReadAsStringAsync(),
            await (await SendAsync(HttpMethod.Put, $"{Url}/{target.Id}/follow", me.Token)).Content.ReadAsStringAsync(),
        };
        foreach (var json in responses)
        {
            Assert.DoesNotContain(target.Email, json);
            Assert.DoesNotContain("@", json);
            foreach (var field in new[] { "email", "password", "lastLogin", "onboarding", "createdAt", "memberSince", "ratings", "isWatched", "inWatchlist", "isFavorite", "reaction", "representative", "signalCount", "positiveCount", "lessPreferred" })
                Assert.DoesNotContain(field, json, StringComparison.OrdinalIgnoreCase);
            foreach (var media in liked) Assert.DoesNotContain($"\"{media.Title}\"", json); // no titles from their history
        }

        var profile = await GetAsync<PublicProfileBody>($"{Url}/{target.Id}", me.Token);
        Assert.NotNull(profile.Taste);
        Assert.InRange(profile.Taste!.TopGenres.Count, 1, 5);
        Assert.True(profile.Taste.Types is null || profile.Taste.Types.Movie + profile.Taste.Types.TvShow > 0); // never a fake "balanced"

        // A profile with too few signals says nothing about taste yet.
        Assert.Null((await GetAsync<PublicProfileBody>($"{Url}/{me.Id}", target.Token)).Taste);
    }

    [Fact]
    public async Task People_are_found_by_display_name_only_with_Turkish_folding()
    {
        var tag = Tag();
        var me = await MemberAsync($"Arayıcı {tag}");
        var isik = await MemberAsync($"Işık Çınar {tag}");
        var other = await MemberAsync($"Başka {tag}");

        async Task<List<Guid>> FindAsync(string q) => (await GetAsync<UserPageBody>($"{Url}?q={Uri.EscapeDataString(q)}&pageSize=40", me.Token)).Items.Select(u => u.Id).ToList();

        Assert.Equal([isik.Id], await FindAsync($"isik cinar {tag}"));
        Assert.Equal([isik.Id], await FindAsync($"IŞIK {tag}"));
        Assert.Equal([isik.Id], await FindAsync($"çın {tag}"));
        Assert.DoesNotContain(me.Id, await FindAsync(tag)); // never yourself
        Assert.Equal(new[] { isik.Id, other.Id }.Order(), (await FindAsync(tag)).Order());
        Assert.Empty(await FindAsync(isik.Email.Split('@')[0])); // the e-mail is not searchable
        Assert.Empty(await FindAsync("example.com"));

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, $"{Url}?q=a", me.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, $"{Url}?q=", me.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, $"{Url}?q=abc&pageSize=41", me.Token)).StatusCode);
    }

    [Fact]
    public async Task Search_and_following_page_without_gaps_newest_follow_first()
    {
        var tag = Tag();
        var me = await MemberAsync($"Sayfalayan {tag}");
        var people = new List<(string Token, Guid Id, string Email)>();
        for (var i = 0; i < 13; i++) people.Add(await MemberAsync($"Üye {tag} {i}"));

        var found = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var body = await GetAsync<UserPageBody>($"{Url}?q={tag}&page={page}&pageSize=5", me.Token);
            Assert.Equal((13, page < 3), (body.TotalCount, body.HasMore));
            found.AddRange(body.Items.Select(u => u.Id));
        }
        Assert.Equal(people.Select(p => p.Id).Order(), found.Order());

        foreach (var person in people) await SendAsync(HttpMethod.Put, $"{Url}/{person.Id}/follow", me.Token);

        var following = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var body = await GetAsync<FollowingPageBody>($"{Url}/me/following?page={page}&pageSize=5", me.Token);
            Assert.Equal((13, 13, 0), (body.TotalCount, body.FollowingCount, body.FollowerCount));
            Assert.All(body.Items, u => Assert.True(u.IsFollowing));
            following.AddRange(body.Items.Select(u => u.Id));
        }
        Assert.Equal(people.Select(p => p.Id).Reverse(), following);

        // Followed members rank first among equal matches by popularity.
        var popular = people[5];
        await SendAsync(HttpMethod.Put, $"{Url}/{popular.Id}/follow", people[0].Token);
        Assert.Equal(popular.Id, (await GetAsync<UserPageBody>($"{Url}?q={tag}&pageSize=1", people[1].Token)).Items[0].Id);
    }
}
