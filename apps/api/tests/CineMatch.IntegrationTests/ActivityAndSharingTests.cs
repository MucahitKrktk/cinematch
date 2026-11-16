using System.Net;
using System.Net.Http.Json;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record ActivityAuthorBody(Guid Id, string DisplayName);

public sealed record ActivityMediaBody(Guid Id, string Title, string Type, int? Year, string? PosterSmallUrl);

public sealed record FeedItemBody(Guid ReviewId, ActivityAuthorBody Author, ActivityMediaBody Media, string Body, bool BodyTruncated, bool ContainsSpoilers, int? Rating, DateTime CreatedAtUtc);

public sealed record FeedPageBody(IReadOnlyList<FeedItemBody> Items, int Page, int PageSize, int TotalCount, bool HasMore);

public sealed record NotificationBody(string Kind, ActivityAuthorBody Actor, ActivityMediaBody? Media, DateTime OccurredAtUtc, bool IsUnread);

public sealed record NotificationsBody(IReadOnlyList<NotificationBody> Items, int UnreadCount);

public sealed record UnreadCountBody(int UnreadCount);

public sealed record SharedSummaryBody(Guid Id, string Name, string? Description, int ItemCount, bool IsPublic);

public sealed record SharedItemBody(ActivityMediaBody Media, int? MatchPercent);

public sealed record SharedListBody(SharedSummaryBody List, Guid OwnerId, string OwnerName, bool IsOwner, IReadOnlyList<SharedItemBody> Items, int TotalCount);

/// <summary>Feed, notifications and shared lists: what crosses from one member to another, and what must not.</summary>
[Collection(ApiCollection.Name)]
public sealed class ActivityAndSharingTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<(string Token, Guid Id)> MemberAsync(string displayName)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/register", new { email = AuthClient.NewEmail(), displayName, password = "Passw0rd!" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadAsync<AuthBody>();
        return (body.AccessToken, body.User.Id);
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string token, object? body = null) =>
        _client.SendAuthorizedAsync(method, url, token, body);

    private async Task<T> GetAsync<T>(string url, string token)
    {
        var response = await SendAsync(HttpMethod.Get, url, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<T>();
    }

    private async Task OkAsync(HttpMethod method, string url, string token, object? body = null)
    {
        var response = await SendAsync(method, url, token, body);
        Assert.True(response.IsSuccessStatusCode, $"{method} {url} → {(int)response.StatusCode}");
    }

    private Task<List<Guid>> MediaIdsAsync(int count) =>
        factory.WithDbAsync(db => db.Media.Where(m => !m.IsAdult).OrderByDescending(m => m.Popularity).ThenBy(m => m.Id).Select(m => m.Id).Take(count).ToListAsync());

    [Fact]
    public async Task Feed_shows_only_reviews_of_followed_members_with_their_rating_and_follows_an_unfollow()
    {
        var me = await MemberAsync("Okur");
        var followed = await MemberAsync("Takip Edilen");
        var stranger = await MemberAsync("Yabancı");
        var media = await MediaIdsAsync(2);

        await OkAsync(HttpMethod.Put, $"/api/v1/users/{followed.Id}/follow", me.Token);
        await OkAsync(HttpMethod.Put, $"/api/v1/media/{media[0]}/rating", followed.Token, new { rating = 9 });
        await OkAsync(HttpMethod.Put, $"/api/v1/media/{media[0]}/review", followed.Token, new { body = new string('a', 700), containsSpoilers = true });
        await OkAsync(HttpMethod.Put, $"/api/v1/media/{media[1]}/review", stranger.Token, new { body = "Görülmemeli.", containsSpoilers = false });

        var feed = await GetAsync<FeedPageBody>("/api/v1/feed", me.Token);

        var item = Assert.Single(feed.Items);
        Assert.Equal((followed.Id, "Takip Edilen", media[0], 9, true), (item.Author.Id, item.Author.DisplayName, item.Media.Id, item.Rating, item.ContainsSpoilers));
        Assert.True(item.BodyTruncated);
        Assert.Equal(600, item.Body.Length);
        Assert.Equal(1, feed.TotalCount);

        // The stranger's own feed is empty, and unfollowing empties mine at once (nothing was copied per reader).
        Assert.Empty((await GetAsync<FeedPageBody>("/api/v1/feed", stranger.Token)).Items);
        await OkAsync(HttpMethod.Delete, $"/api/v1/users/{followed.Id}/follow", me.Token);
        Assert.Empty((await GetAsync<FeedPageBody>("/api/v1/feed", me.Token)).Items);

        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/feed")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, "/api/v1/feed?pageSize=500", me.Token)).StatusCode);
    }

    [Fact]
    public async Task Notifications_list_new_followers_and_followee_reviews_and_are_read_once_seen()
    {
        var me = await MemberAsync("Ben");
        var fan = await MemberAsync("Hayran");
        var critic = await MemberAsync("Eleştirmen");
        var media = (await MediaIdsAsync(1))[0];

        Assert.Equal(0, (await GetAsync<UnreadCountBody>("/api/v1/notifications/unread-count", me.Token)).UnreadCount);

        await OkAsync(HttpMethod.Put, $"/api/v1/users/{me.Id}/follow", fan.Token);
        await OkAsync(HttpMethod.Put, $"/api/v1/users/{critic.Id}/follow", me.Token);
        await OkAsync(HttpMethod.Put, $"/api/v1/media/{media}/review", critic.Token, new { body = "İzlenmeli.", containsSpoilers = false });

        var first = await GetAsync<NotificationsBody>("/api/v1/notifications", me.Token);
        Assert.Equal(2, first.UnreadCount);
        Assert.Equal(["FolloweeReview", "NewFollower"], first.Items.Select(n => n.Kind).Order());
        Assert.All(first.Items, n => Assert.True(n.IsUnread));
        Assert.Equal(media, first.Items.Single(n => n.Kind == "FolloweeReview").Media!.Id);
        Assert.Equal(fan.Id, first.Items.Single(n => n.Kind == "NewFollower").Actor.Id);

        // My own follow of the critic is not a notification for me, and the critic sees one new follower.
        Assert.Equal("NewFollower", Assert.Single((await GetAsync<NotificationsBody>("/api/v1/notifications", critic.Token)).Items).Kind);

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Post, "/api/v1/notifications/seen", me.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Post, "/api/v1/notifications/seen", me.Token)).StatusCode);
        var seen = await GetAsync<NotificationsBody>("/api/v1/notifications", me.Token);
        Assert.Equal(0, seen.UnreadCount);
        Assert.Equal(2, seen.Items.Count);
        Assert.All(seen.Items, n => Assert.False(n.IsUnread));

        // Seeing my notifications does not mark anyone else's.
        Assert.Equal(1, (await GetAsync<UnreadCountBody>("/api/v1/notifications/unread-count", critic.Token)).UnreadCount);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/notifications")).StatusCode);
    }

    [Fact]
    public async Task A_list_is_private_until_shared_then_readable_by_anyone_but_writable_only_by_its_owner()
    {
        var owner = await MemberAsync("Liste Sahibi");
        var visitor = await MemberAsync("Ziyaretçi");
        var media = (await MediaIdsAsync(1))[0];

        var created = await SendAsync(HttpMethod.Post, "/api/v1/lists", owner.Token, new { name = "Paylaşılacak", description = "Açıklama" });
        var list = await created.ReadAsync<SharedSummaryBody>();
        Assert.False(list.IsPublic);
        await OkAsync(HttpMethod.Put, $"/api/v1/lists/{list.Id}/items/{media}", owner.Token);
        var shared = $"/api/v1/lists/shared/{list.Id}";

        // Private: a 404 for everyone but the owner, exactly like a list that does not exist.
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(shared)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, shared, visitor.Token)).StatusCode);
        Assert.True((await GetAsync<SharedListBody>(shared, owner.Token)).IsOwner);

        // An edit that says nothing about visibility keeps it; sharing is explicit.
        await OkAsync(HttpMethod.Put, $"/api/v1/lists/{list.Id}", owner.Token, new { name = "Paylaşılacak", description = "Açıklama" });
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(shared)).StatusCode);
        await OkAsync(HttpMethod.Put, $"/api/v1/lists/{list.Id}", owner.Token, new { name = "Paylaşılan", description = "Açıklama", isPublic = true });
        await OkAsync(HttpMethod.Put, $"/api/v1/lists/{list.Id}", owner.Token, new { name = "Paylaşılan", description = "Açıklama" });

        var guest = await (await _client.GetAsync(shared)).ReadAsync<SharedListBody>();
        Assert.Equal(("Paylaşılan", true, "Liste Sahibi", owner.Id, false, 1), (guest.List.Name, guest.List.IsPublic, guest.OwnerName, guest.OwnerId, guest.IsOwner, guest.TotalCount));
        Assert.Equal(media, Assert.Single(guest.Items).Media.Id);
        Assert.Null(guest.Items[0].MatchPercent); // a guest has no taste profile; the owner's is never shown

        var member = await GetAsync<SharedListBody>(shared, visitor.Token);
        Assert.False(member.IsOwner);
        Assert.NotNull(member.Items[0].MatchPercent);

        // Public means readable, never writable: the owner-only endpoints still answer 404 to others.
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/api/v1/lists/{list.Id}", visitor.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Put, $"/api/v1/lists/{list.Id}", visitor.Token, new { name = "Ele geçirildi", isPublic = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Delete, $"/api/v1/lists/{list.Id}/items/{media}", visitor.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Delete, $"/api/v1/lists/{list.Id}", visitor.Token)).StatusCode);

        // Un-sharing closes the link again.
        await OkAsync(HttpMethod.Put, $"/api/v1/lists/{list.Id}", owner.Token, new { name = "Paylaşılan", isPublic = false });
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(shared)).StatusCode);
    }
}
