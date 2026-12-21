using System.Net;
using System.Net.Http.Json;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record BlockedUserBody(Guid Id, string DisplayName);

public sealed record BlockableProfileBody(Guid Id, string DisplayName, bool IsFollowing, bool IsBlocked);

public sealed record ModerationReportBody(string Reason, string? Note, string? ListName);

public sealed record ModerationItemBody(
    string Target, Guid Id, Guid MemberId, string MemberName, bool MemberSuspended, string? MediaTitle, string? Body, bool IsRemoved, IReadOnlyList<ModerationReportBody> Reports);

public sealed record ModerationQueueBody(IReadOnlyList<ModerationItemBody> Items, bool HasMore);

/// <summary>Blocking, the content filter, reports and the moderation queue: what app stores require of member content.</summary>
[Collection(ApiCollection.Name)]
public sealed class CommunitySafetyTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private sealed record Member(string Token, Guid Id, string Email, string Name);

    private static string Tag() => new(Guid.NewGuid().ToString("N").Select(c => (char)('a' + c % 26)).Take(8).ToArray());

    private async Task<Member> MemberAsync(string name)
    {
        var email = AuthClient.NewEmail();
        var response = await _client.PostAsJsonAsync("/api/v1/auth/register", new { email, displayName = name, password = "Passw0rd!" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadAsync<AuthBody>();
        return new Member(body.AccessToken, body.User.Id, email, name);
    }

    private async Task<Member> ModeratorAsync()
    {
        var member = await MemberAsync("Moderatör");
        await factory.WithDbAsync(db => db.Users.Where(u => u.Id == member.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsModerator, true)));
        return member;
    }

    private Task<Guid> MediaAsync(string title) => factory.WithDbAsync(db => db.Media.Where(m => m.Title == title).Select(m => m.Id).SingleAsync());

    private async Task SendAsync(HttpMethod method, string url, Member member, HttpStatusCode expected, object? body = null)
    {
        var response = await _client.SendAuthorizedAsync(method, "/api/v1" + url, member.Token, body);
        Assert.Equal(expected, response.StatusCode);
    }

    private async Task<T> GetAsync<T>(string url, Member? member)
    {
        var response = member is null ? await _client.GetAsync("/api/v1" + url) : await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1" + url, member.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<T>();
    }

    private async Task<ReviewBody> ReviewAsync(Member author, Guid media, string body)
    {
        var response = await _client.SendAuthorizedAsync(HttpMethod.Put, $"/api/v1/media/{media}/review", author.Token, new { body, containsSpoilers = false });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<ReviewBody>();
    }

    private async Task<bool> SeesReviewAsync(Member? viewer, Guid media, Guid review) =>
        (await GetAsync<ReviewPageBody>($"/media/{media}/reviews?pageSize=50", viewer)).Items.Any(r => r.Id == review);

    [Fact]
    public async Task A_block_hides_both_members_from_each_other_and_ends_their_follows()
    {
        var tag = Tag();
        var (ayse, mert, other) = (await MemberAsync($"Ayşe {tag}"), await MemberAsync($"Mert {tag}"), await MemberAsync($"Diğer {tag}"));
        var media = await MediaAsync("Arrival");
        var (byAyse, byMert) = (await ReviewAsync(ayse, media, "Ayşe'nin yorumu"), await ReviewAsync(mert, media, "Mert'in yorumu"));
        await SendAsync(HttpMethod.Put, $"/users/{mert.Id}/follow", ayse, HttpStatusCode.OK);
        await SendAsync(HttpMethod.Put, $"/users/{ayse.Id}/follow", mert, HttpStatusCode.OK);

        for (var i = 0; i < 2; i++) await SendAsync(HttpMethod.Put, $"/users/{mert.Id}/block", ayse, HttpStatusCode.NoContent);

        Assert.False(await SeesReviewAsync(ayse, media, byMert.Id));
        Assert.False(await SeesReviewAsync(mert, media, byAyse.Id));
        Assert.True(await SeesReviewAsync(other, media, byMert.Id));
        Assert.True(await SeesReviewAsync(null, media, byAyse.Id));
        Assert.Equal(0, await factory.WithDbAsync(db => db.UserFollows.CountAsync(f => f.FollowerId == ayse.Id || f.FolloweeId == ayse.Id)));
        Assert.DoesNotContain((await GetAsync<UserPageBody>($"/users?q={tag}", ayse)).Items, u => u.Id == mert.Id);
        Assert.DoesNotContain((await GetAsync<UserPageBody>($"/users?q={tag}", mert)).Items, u => u.Id == ayse.Id);

        // The blocker can still open the member to undo it; the blocked member finds nothing, and cannot follow back.
        var card = await GetAsync<BlockableProfileBody>($"/users/{mert.Id}", ayse);
        Assert.Equal((mert.Name, true), (card.DisplayName, card.IsBlocked));
        await SendAsync(HttpMethod.Get, $"/users/{ayse.Id}", mert, HttpStatusCode.NotFound);
        await SendAsync(HttpMethod.Put, $"/users/{ayse.Id}/follow", mert, HttpStatusCode.NotFound);
        Assert.Equal([mert.Id], (await GetAsync<List<BlockedUserBody>>("/users/me/blocked", ayse)).Select(b => b.Id));
        Assert.Empty(await GetAsync<List<BlockedUserBody>>("/users/me/blocked", mert));

        for (var i = 0; i < 2; i++) await SendAsync(HttpMethod.Delete, $"/users/{mert.Id}/block", ayse, HttpStatusCode.NoContent);
        Assert.True(await SeesReviewAsync(ayse, media, byMert.Id));
        Assert.False((await GetAsync<BlockableProfileBody>($"/users/{mert.Id}", ayse)).IsFollowing);
    }

    [Fact]
    public async Task Blocking_yourself_is_refused() 
    {
        var me = await MemberAsync("Kendim");
        await SendAsync(HttpMethod.Put, $"/users/{me.Id}/block", me, HttpStatusCode.UnprocessableEntity);
        await SendAsync(HttpMethod.Put, $"/users/{Guid.NewGuid()}/block", me, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Parallel_blocks_leave_one_row()
    {
        var (me, other) = (await MemberAsync("Hızlı"), await MemberAsync("Hedef"));
        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => _client.SendAuthorizedAsync(HttpMethod.Put, $"/api/v1/users/{other.Id}/block", me.Token)));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Equal(1, await factory.WithDbAsync(db => db.UserBlocks.CountAsync(b => b.BlockerId == me.Id)));
    }

    [Fact]
    public async Task Offensive_text_is_refused_everywhere_members_can_see_it()
    {
        var me = await MemberAsync("Temiz");
        var media = await MediaAsync("Arrival");
        await SendAsync(HttpMethod.Put, $"/media/{media}/review", me, HttpStatusCode.BadRequest, new { body = "siktir", containsSpoilers = false });
        await SendAsync(HttpMethod.Patch, "/users/me", me, HttpStatusCode.BadRequest, new { displayName = "Orospu" });
        await SendAsync(HttpMethod.Post, "/lists", me, HttpStatusCode.BadRequest, new { name = "amk listesi" });
        await SendAsync(HttpMethod.Post, "/lists", me, HttpStatusCode.BadRequest, new { name = "Liste", description = "fuck" });
        var register = await _client.PostAsJsonAsync("/api/v1/auth/register", new { email = AuthClient.NewEmail(), displayName = "piç", password = "Passw0rd!" });
        Assert.Equal(HttpStatusCode.BadRequest, register.StatusCode);
    }

    [Fact]
    public async Task The_queue_is_for_moderators_only()
    {
        var member = await MemberAsync("Üye");
        await SendAsync(HttpMethod.Get, "/moderation/queue", member, HttpStatusCode.Forbidden);
        await SendAsync(HttpMethod.Post, $"/moderation/members/{Guid.NewGuid()}", member, HttpStatusCode.Forbidden, new { action = "Remove" });
        await SendAsync(HttpMethod.Post, $"/moderation/reviews/{Guid.NewGuid()}", member, HttpStatusCode.Forbidden, new { action = "Remove" });
    }

    [Fact]
    public async Task A_reported_review_can_be_removed_and_restored()
    {
        var (author, reporter, moderator) = (await MemberAsync("Yazar"), await MemberAsync("Şikâyetçi"), await ModeratorAsync());
        var media = await MediaAsync("Parasite");
        var review = await ReviewAsync(author, media, "Tartışmalı yorum");
        await SendAsync(HttpMethod.Post, $"/reviews/{review.Id}/report", reporter, HttpStatusCode.NoContent, new { reason = "Abuse", note = "Hakaret" });

        var item = Assert.Single((await GetAsync<ModerationQueueBody>("/moderation/queue", moderator)).Items, i => i.Id == review.Id);
        Assert.Equal(("Review", "Tartışmalı yorum", author.Id, false), (item.Target, item.Body, item.MemberId, item.IsRemoved));
        Assert.Equal(("Abuse", "Hakaret"), (Assert.Single(item.Reports).Reason, item.Reports[0].Note));

        await SendAsync(HttpMethod.Post, $"/moderation/reviews/{review.Id}", moderator, HttpStatusCode.NoContent, new { action = "Remove" });
        Assert.False(await SeesReviewAsync(reporter, media, review.Id));
        Assert.False(await SeesReviewAsync(null, media, review.Id));
        Assert.True(await SeesReviewAsync(author, media, review.Id)); // the author still sees it, marked as removed
        await ReviewAsync(author, media, "Düzenlenmiş hâli");
        Assert.False(await SeesReviewAsync(null, media, review.Id)); // editing does not bring it back
        Assert.DoesNotContain((await GetAsync<ModerationQueueBody>("/moderation/queue", moderator)).Items, i => i.Id == review.Id);
        Assert.True(Assert.Single((await GetAsync<ModerationQueueBody>("/moderation/queue?view=Removed", moderator)).Items, i => i.Id == review.Id).IsRemoved);

        await SendAsync(HttpMethod.Post, $"/moderation/reviews/{review.Id}", moderator, HttpStatusCode.NoContent, new { action = "Restore" });
        Assert.True(await SeesReviewAsync(null, media, review.Id));
    }

    [Fact]
    public async Task A_dismissed_report_leaves_the_review_and_the_queue()
    {
        var (author, reporter, moderator) = (await MemberAsync("Yazar"), await MemberAsync("Şikâyetçi"), await ModeratorAsync());
        var media = await MediaAsync("Parasite");
        var review = await ReviewAsync(author, media, "Masum yorum");
        await SendAsync(HttpMethod.Post, $"/reviews/{review.Id}/report", reporter, HttpStatusCode.NoContent, new { reason = "Other" });
        await SendAsync(HttpMethod.Post, $"/moderation/reviews/{review.Id}", moderator, HttpStatusCode.NoContent, new { action = "Dismiss" });
        Assert.True(await SeesReviewAsync(null, media, review.Id));
        Assert.DoesNotContain((await GetAsync<ModerationQueueBody>("/moderation/queue", moderator)).Items, i => i.Id == review.Id);
    }

    [Fact]
    public async Task Suspending_a_reported_member_hides_everything_and_ends_their_sessions()
    {
        var tag = Tag();
        var (target, reporter, moderator) = (await MemberAsync($"Kötü {tag}"), await MemberAsync("Şikâyetçi"), await ModeratorAsync());
        var media = await MediaAsync("Parasite");
        var review = await ReviewAsync(target, media, "Bir yorum");
        var created = await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/lists", target.Token, new { name = "Paylaşılan", isPublic = true });
        var listId = (await created.ReadAsync<BlockedUserBody>()).Id;

        for (var i = 0; i < 2; i++)
            await SendAsync(HttpMethod.Post, $"/users/{target.Id}/report", reporter, HttpStatusCode.NoContent, new { reason = "Abuse", listId });
        await SendAsync(HttpMethod.Post, $"/users/{reporter.Id}/report", reporter, HttpStatusCode.UnprocessableEntity, new { reason = "Abuse" });
        var item = Assert.Single((await GetAsync<ModerationQueueBody>("/moderation/queue", moderator)).Items, i => i.Id == target.Id);
        Assert.Equal("Paylaşılan", Assert.Single(item.Reports).ListName);

        await SendAsync(HttpMethod.Post, $"/moderation/members/{target.Id}", moderator, HttpStatusCode.NoContent, new { action = "Remove" });
        Assert.False(await SeesReviewAsync(null, media, review.Id));
        await SendAsync(HttpMethod.Get, $"/users/{target.Id}", reporter, HttpStatusCode.NotFound);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/v1/lists/shared/{listId}")).StatusCode);
        Assert.Equal(0, await factory.WithDbAsync(db => db.RefreshTokens.CountAsync(t => t.UserId == target.Id)));
        // The right password learns why; a wrong one learns nothing.
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PostAsJsonAsync("/api/v1/auth/login", new { email = target.Email, password = "Passw0rd!" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/api/v1/auth/login", new { email = target.Email, password = "Yanlış123" })).StatusCode);

        await SendAsync(HttpMethod.Post, $"/moderation/members/{target.Id}", moderator, HttpStatusCode.NoContent, new { action = "Restore" });
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync("/api/v1/auth/login", new { email = target.Email, password = "Passw0rd!" })).StatusCode);
        Assert.True(await SeesReviewAsync(null, media, review.Id));
    }

    [Fact]
    public async Task A_moderator_cannot_be_suspended()
    {
        var (first, second) = (await ModeratorAsync(), await ModeratorAsync());
        await SendAsync(HttpMethod.Post, $"/moderation/members/{second.Id}", first, HttpStatusCode.UnprocessableEntity, new { action = "Remove" });
    }
}
