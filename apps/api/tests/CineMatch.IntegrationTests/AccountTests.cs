using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using System.Text.Json;
using CineMatch.Application.Auth;
using CineMatch.Domain.Recommendations;
using CineMatch.Domain.Reviews;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record ProblemBody(string? Title, int Status, Dictionary<string, string[]>? Errors);

[Collection(ApiCollection.Name)]
public sealed partial class AccountTests(ApiFactory factory)
{
    private const string Password = "Passw0rd!";
    private const string NewPassword = "N3wPassword!";
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<(AuthBody Body, string Refresh, string Email)> MemberAsync(string displayName = "Test")
    {
        var email = AuthClient.NewEmail();
        var response = await _client.PostAsJsonAsync("/api/v1/auth/register", new { email, displayName, password = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadAsync<AuthBody>(), AuthClient.RefreshCookie(response).Value!, email);
    }

    private Task<HttpResponseMessage> ForgotAsync(string email) => _client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });

    private Task<HttpResponseMessage> ResetAsync(string token, string password = NewPassword) =>
        _client.PostAsJsonAsync("/api/v1/auth/reset-password", new { token, newPassword = password });

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });

    private async Task<string> ResetTokenAsync(string email, int mailNumber = 1)
    {
        var mails = await factory.Emails.WaitForAsync(email, mailNumber);
        return TokenPattern().Match(mails[mailNumber - 1].TextBody).Groups[1].Value;
    }

    [GeneratedRegex(@"/reset-password#token=(\S+)")]
    private static partial Regex TokenPattern();

    private static async Task<ProblemBody> ProblemAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemBody>(AuthClient.Json))!;


    // ---- forgot / reset ---------------------------------------------------------------------------------

    [Fact]
    public async Task Forgot_password_answers_identically_for_known_and_unknown_addresses_and_mails_only_the_member()
    {
        var member = await MemberAsync();
        var unknown = AuthClient.NewEmail();

        var forUnknown = await ForgotAsync(unknown);
        var forMember = await ForgotAsync(member.Email);

        Assert.Equal(HttpStatusCode.Accepted, forUnknown.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, forMember.StatusCode);
        Assert.Equal(await forUnknown.Content.ReadAsStringAsync(), await forMember.Content.ReadAsStringAsync());

        var token = await ResetTokenAsync(member.Email);
        Assert.NotEmpty(token);
        Assert.Empty(factory.Emails.To(unknown)); // queue is FIFO: the unknown address was handled first and sent nothing

        // The link opens the web app; the secret sits in the fragment, so it never reaches a server log or Referer header.
        var mail = factory.Emails.To(member.Email)[0];
        Assert.Contains("/reset-password#token=", mail.TextBody);
        Assert.DoesNotContain("?token=", mail.TextBody);
    }

    [Fact]
    public async Task Only_a_hash_of_the_reset_token_is_stored()
    {
        var member = await MemberAsync();
        await ForgotAsync(member.Email);
        var token = await ResetTokenAsync(member.Email);

        var hashes = await factory.WithDbAsync(db => db.PasswordResetTokens.Where(t => t.UserId == member.Body.User.Id).Select(t => t.TokenHash).ToListAsync());
        var stored = Assert.Single(hashes);
        Assert.NotEqual(token, stored);
        Assert.DoesNotContain(token, stored);
    }

    [Fact]
    public async Task A_reset_link_sets_the_password_ends_every_session_and_works_exactly_once()
    {
        var member = await MemberAsync();
        await ForgotAsync(member.Email);
        var token = await ResetTokenAsync(member.Email);

        var reset = await ResetAsync(token);
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(member.Email, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(member.Email, NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.RefreshAsync(member.Refresh)).StatusCode); // old session is gone

        var again = await ResetAsync(token, "An0therPass!");
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(member.Email, NewPassword)).StatusCode); // the replay changed nothing

        var notice = await factory.Emails.WaitForAsync(member.Email, 2);
        Assert.Contains("şifresi az önce değiştirildi", notice[1].TextBody);
    }

    [Fact]
    public async Task Missing_unknown_expired_and_weak_requests_are_rejected_without_changing_anything()
    {
        var member = await MemberAsync();
        await ForgotAsync(member.Email);
        var token = await ResetTokenAsync(member.Email);

        var unknown = await ResetAsync("not-a-real-token");
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        var unknownProblem = await ProblemAsync(unknown);
        Assert.Contains("token", unknownProblem.Errors!.Keys);

        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(token, "short1")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(token, "noDigitsHere")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync("")).StatusCode);

        factory.Clock.Shift(TimeSpan.FromMinutes(61));
        try
        {
            var expired = await ResetAsync(token);
            Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
            // Same answer as for an unknown token: nothing tells an attacker the link once existed.
            Assert.Equal(unknownProblem.Errors!["token"], (await ProblemAsync(expired)).Errors!["token"]);
        }
        finally
        {
            factory.Clock.Reset();
        }

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(member.Email, Password)).StatusCode);
    }

    [Fact]
    public async Task A_newer_link_replaces_the_older_one_and_mail_bombing_is_throttled()
    {
        var member = await MemberAsync();
        await ForgotAsync(member.Email);
        var first = await ResetTokenAsync(member.Email);

        await ForgotAsync(member.Email); // inside the cooldown: accepted, but no second mail
        await ForgotAsync(member.Email);

        factory.Clock.Shift(TimeSpan.FromMinutes(3));
        try
        {
            await ForgotAsync(member.Email);
            var second = await ResetTokenAsync(member.Email, 2);
            Assert.NotEqual(first, second);
            Assert.Equal(2, factory.Emails.To(member.Email).Count);

            Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(first)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(second)).StatusCode);
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task Concurrent_use_of_one_link_lets_exactly_one_request_win()
    {
        var member = await MemberAsync();
        await ForgotAsync(member.Email);
        var token = await ResetTokenAsync(member.Email);

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => ResetAsync(token, $"Passw0rd{i}!")));

        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.NoContent));
        Assert.All(results.Where(r => r.StatusCode != HttpStatusCode.NoContent), r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
    }

    [Fact]
    public async Task Resetting_clears_a_lockout_so_the_recovered_owner_can_sign_in()
    {
        var member = await MemberAsync();
        for (var i = 0; i < AuthService.MaxFailedLogins; i++) await LoginAsync(member.Email, "Wrong-pass1");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(member.Email, Password)).StatusCode);

        await ForgotAsync(member.Email);
        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(await ResetTokenAsync(member.Email))).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(member.Email, NewPassword)).StatusCode);
    }

    // ---- change password --------------------------------------------------------------------------------

    private Task<HttpResponseMessage> ChangePasswordAsync(string token, string current, string next, string? refresh = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/auth/password") { Content = JsonContent.Create(new { currentPassword = current, newPassword = next }) };
        request.Headers.Authorization = new("Bearer", token);
        if (refresh is not null) request.Headers.Add("Cookie", $"{AuthClient.CookieName}={refresh}");
        return _client.SendAsync(request);
    }

    [Fact]
    public async Task Changing_the_password_keeps_this_session_and_ends_every_other()
    {
        var member = await MemberAsync();
        var other = await LoginAsync(member.Email, Password); // a second device
        var otherRefresh = AuthClient.RefreshCookie(other).Value!;

        var response = await ChangePasswordAsync(member.Body.AccessToken, Password, NewPassword, member.Refresh);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // The stale device retrying is a plain 401 and must not take this device's session down with it.
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.RefreshAsync(otherRefresh)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.RefreshAsync(member.Refresh)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(member.Email, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(member.Email, NewPassword)).StatusCode);
        await factory.Emails.WaitForAsync(member.Email);
    }

    [Fact]
    public async Task Changing_the_password_without_a_session_cookie_ends_every_session()
    {
        var member = await MemberAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await ChangePasswordAsync(member.Body.AccessToken, Password, NewPassword)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.RefreshAsync(member.Refresh)).StatusCode);
    }

    [Fact]
    public async Task A_wrong_current_password_is_a_field_error_not_a_401_and_repeated_guessing_locks_out()
    {
        var member = await MemberAsync();

        var wrong = await ChangePasswordAsync(member.Body.AccessToken, "Wrong-pass1", NewPassword, member.Refresh);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode); // a 401 would make the client think its session expired
        Assert.Contains("currentPassword", (await ProblemAsync(wrong)).Errors!.Keys);

        Assert.Equal(HttpStatusCode.BadRequest, (await ChangePasswordAsync(member.Body.AccessToken, Password, Password, member.Refresh)).StatusCode); // same password
        Assert.Equal(HttpStatusCode.BadRequest, (await ChangePasswordAsync(member.Body.AccessToken, Password, "weak", member.Refresh)).StatusCode);

        for (var i = 0; i < AuthService.MaxFailedLogins; i++) await ChangePasswordAsync(member.Body.AccessToken, "Wrong-pass1", NewPassword, member.Refresh);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await ChangePasswordAsync(member.Body.AccessToken, Password, NewPassword, member.Refresh)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(member.Email, Password)).StatusCode); // same per-account throttle as sign-in
    }

    [Fact]
    public async Task Changing_the_password_requires_a_session_and_voids_open_reset_links()
    {
        var anonymous = await _client.PutAsJsonAsync("/api/v1/auth/password", new { currentPassword = Password, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var member = await MemberAsync();
        await ForgotAsync(member.Email);
        var link = await ResetTokenAsync(member.Email);
        Assert.Equal(HttpStatusCode.NoContent, (await ChangePasswordAsync(member.Body.AccessToken, Password, NewPassword, member.Refresh)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(link, "An0therPass!")).StatusCode);
    }

    // ---- display name -----------------------------------------------------------------------------------

    [Fact]
    public async Task The_display_name_can_be_changed_and_is_validated()
    {
        var tag = new string(Guid.NewGuid().ToString("N").Select(c => (char)('a' + c % 26)).Take(8).ToArray());
        var member = await MemberAsync("Eski Ad");

        var response = await _client.SendAuthorizedAsync(HttpMethod.Patch, "/api/v1/users/me", member.Body.AccessToken, new { displayName = $"  Yeni {tag}  " });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($"Yeni {tag}", (await response.ReadAsync<UserBody>()).DisplayName);

        var me = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/auth/me", member.Body.AccessToken)).ReadAsync<UserBody>();
        Assert.Equal($"Yeni {tag}", me.DisplayName);

        var other = await MemberAsync("Bakan");
        var found = await (await _client.SendAuthorizedAsync(HttpMethod.Get, $"/api/v1/users?q=Yeni%20{tag}", other.Body.AccessToken)).ReadAsync<UserPageBody>();
        Assert.Contains(found.Items, u => u.Id == member.Body.User.Id); // the people search follows the new name

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAuthorizedAsync(HttpMethod.Patch, "/api/v1/users/me", member.Body.AccessToken, new { displayName = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAuthorizedAsync(HttpMethod.Patch, "/api/v1/users/me", member.Body.AccessToken, new { displayName = new string('a', 51) })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PatchAsJsonAsync("/api/v1/users/me", new { displayName = "Anonim" })).StatusCode);
    }

    // ---- delete + export --------------------------------------------------------------------------------

    private async Task<Guid> MediaIdAsync(string title) => await factory.WithDbAsync(db => db.Media.Where(m => m.Title == title).Select(m => m.Id).SingleAsync());

    private Task<HttpResponseMessage> ActAsync(string token, Guid mediaId, string action) =>
        _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", token, new { mediaId, action, source = "Library" });

    /// <summary>A member with a row in every user-bound table, so deletion can be proven to leave none behind.</summary>
    private async Task<(AuthBody Body, string Refresh, string Email, AuthBody Friend)> PopulatedMemberAsync()
    {
        var member = await MemberAsync("Silinecek");
        var friend = (await MemberAsync("Arkadaş")).Body;
        var joker = await MediaIdAsync("Joker");
        var whiplash = await MediaIdAsync("Whiplash");

        await ActAsync(member.Body.AccessToken, joker, "Watched");
        await ActAsync(member.Body.AccessToken, whiplash, "Favorite");
        var list = await (await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/lists", member.Body.AccessToken, new { name = "Listem", description = "x" })).Content.ReadFromJsonAsync<JsonElement>();
        await _client.SendAuthorizedAsync(HttpMethod.Put, $"/api/v1/lists/{list.GetProperty("id").GetGuid()}/items/{joker}", member.Body.AccessToken);
        await _client.SendAuthorizedAsync(HttpMethod.Put, $"/api/v1/users/{friend.User.Id}/follow", member.Body.AccessToken); // member follows friend
        await _client.SendAuthorizedAsync(HttpMethod.Put, $"/api/v1/users/{member.Body.User.Id}/follow", friend.AccessToken); // friend follows member
        await ForgotAsync(member.Email);

        await factory.WithDbAsync(async db =>
        {
            db.Reviews.Add(Review.Write(member.Body.User.Id, joker, "Harika film", containsSpoilers: true));
            var friendReview = Review.Write(friend.User.Id, whiplash, "Arkadaşın yorumu", containsSpoilers: false);
            db.Reviews.Add(friendReview);
            db.ReviewReports.Add(ReviewReport.File(friendReview.Id, friend.User.Id, member.Body.User.Id, ReportReason.Spam, "şüpheli", DateTime.UtcNow)); // filed by the member
            db.UserBlocks.Add(Domain.Social.UserBlock.Create(member.Body.User.Id, friend.User.Id, DateTime.UtcNow));
            db.UserBlocks.Add(Domain.Social.UserBlock.Create(friend.User.Id, member.Body.User.Id, DateTime.UtcNow));
            db.MemberReports.Add(Domain.Social.MemberReport.File(member.Body.User.Id, friend.User.Id, null, Domain.Reviews.ReportReason.Abuse, null, DateTime.UtcNow));
            db.RecommendationImpressions.Add(RecommendationImpression.Create(member.Body.User.Id, joker, RecommendationSurface.Home, 1, "v1", 1, null, null, DateTime.UtcNow));
            db.ShadowRecommendations.Add(ShadowRecommendation.Create(member.Body.User.Id, joker, RecommendationSurface.Home, 1, "v2", 1, 0.5, 0.5, 2, DateTime.UtcNow));
            await db.SaveChangesAsync();
            return 0;
        });
        return (member.Body, member.Refresh, member.Email, friend);
    }

    private Task<int> RowsOfAsync(Guid userId) => factory.WithDbAsync(async db =>
        await db.Users.CountAsync(u => u.Id == userId)
        + await db.RefreshTokens.CountAsync(t => t.UserId == userId)
        + await db.PasswordResetTokens.CountAsync(t => t.UserId == userId)
        + await db.UserMediaInteractions.CountAsync(i => i.UserId == userId)
        + await db.InteractionEvents.CountAsync(e => e.UserId == userId)
        + await db.UserLists.CountAsync(l => l.UserId == userId)
        + await db.UserListItems.CountAsync(i => db.UserLists.Any(l => l.Id == i.ListId && l.UserId == userId))
        + await db.Reviews.CountAsync(r => r.UserId == userId)
        + await db.ReviewReports.CountAsync(r => r.ReporterId == userId || db.Reviews.Any(v => v.Id == r.ReviewId && v.UserId == userId))
        + await db.UserFollows.CountAsync(f => f.FollowerId == userId || f.FolloweeId == userId)
        + await db.UserBlocks.CountAsync(b => b.BlockerId == userId || b.BlockedId == userId)
        + await db.MemberReports.CountAsync(r => r.ReporterId == userId || r.ReportedUserId == userId)
        + await db.RecommendationImpressions.CountAsync(i => i.UserId == userId)
        + await db.ShadowRecommendations.CountAsync(s => s.UserId == userId));

    private Task<HttpResponseMessage> DeleteAsync(string token, string password) =>
        _client.SendAuthorizedAsync(HttpMethod.Delete, "/api/v1/users/me", token, new { password });

    [Fact]
    public async Task Deleting_the_account_removes_every_row_bound_to_the_user_and_nothing_of_anyone_else()
    {
        var m = await PopulatedMemberAsync();
        Assert.True(await RowsOfAsync(m.Body.User.Id) >= 12); // the fixture really does cover every table
        var friendRowsBefore = await RowsOfAsync(m.Friend.User.Id);
        var friendBefore = await factory.WithDbAsync(db => db.UserMediaInteractions.CountAsync(i => i.UserId == m.Friend.User.Id));
        Assert.True(friendRowsBefore > 0);

        var wrong = await DeleteAsync(m.Body.AccessToken, "Wrong-pass1");
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Contains("password", (await ProblemAsync(wrong)).Errors!.Keys);
        Assert.Equal(1, await factory.WithDbAsync(db => db.Users.CountAsync(u => u.Id == m.Body.User.Id))); // a wrong password deletes nothing

        var response = await DeleteAsync(m.Body.AccessToken, Password);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null(AuthClient.RefreshCookie(response).Value); // cookie cleared
        Assert.Equal(0, await RowsOfAsync(m.Body.User.Id));
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(m.Email, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.RefreshAsync(m.Refresh)).StatusCode);

        // The friend keeps their own data; only the follow edge that pointed at the deleted account went with it.
        Assert.Equal(friendBefore, await factory.WithDbAsync(db => db.UserMediaInteractions.CountAsync(i => i.UserId == m.Friend.User.Id)));
        var friendCard = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/users/me/following", m.Friend.AccessToken)).ReadAsync<FollowingPageBody>();
        Assert.Equal(0, friendCard.FollowingCount);
        Assert.Equal(0, friendCard.FollowerCount);
    }

    [Fact]
    public async Task Deleting_requires_a_session_and_the_password()
    {
        var anonymous = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/v1/users/me") { Content = JsonContent.Create(new { password = Password }) });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var member = await MemberAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await DeleteAsync(member.Body.AccessToken, "")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(member.Email, Password)).StatusCode);
    }

    [Fact]
    public async Task Export_contains_the_callers_own_data_and_nothing_that_belongs_to_anyone_else()
    {
        var m = await PopulatedMemberAsync();
        var stranger = await MemberAsync("Yabancı");
        await ActAsync(stranger.Body.AccessToken, await MediaIdAsync("Parasite"), "Favorite");
        await factory.WithDbAsync(async db =>
        {
            db.Reviews.Add(Review.Write(stranger.Body.User.Id, await db.Media.Where(x => x.Title == "Parasite").Select(x => x.Id).SingleAsync(), "Yabancının yorumu", false));
            await db.SaveChangesAsync();
            return 0;
        });

        var response = await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/users/me/export", m.Body.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("attachment", response.Content.Headers.ContentDisposition?.ToString());
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());

        var text = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        Assert.Equal(m.Email, root.GetProperty("account").GetProperty("email").GetString());
        Assert.Equal("Silinecek", root.GetProperty("account").GetProperty("displayName").GetString());

        var library = root.GetProperty("library").EnumerateArray().Select(i => i.GetProperty("title").GetString()).ToList();
        Assert.Contains("Joker", library);
        Assert.Contains("Whiplash", library);
        Assert.DoesNotContain("Parasite", library); // the stranger's favourite
        Assert.Equal("Listem", Assert.Single(root.GetProperty("lists").EnumerateArray()).GetProperty("name").GetString());
        Assert.Equal("Harika film", Assert.Single(root.GetProperty("reviews").EnumerateArray()).GetProperty("body").GetString());
        var filed = Assert.Single(root.GetProperty("reviewReportsFiled").EnumerateArray());
        Assert.Equal("Spam", filed.GetProperty("reason").GetString());
        Assert.DoesNotContain("Arkadaşın yorumu", text); // the reported review's text is someone else's data
        Assert.Equal(m.Friend.User.DisplayName, Assert.Single(root.GetProperty("following").EnumerateArray()).GetProperty("displayName").GetString());
        Assert.Equal(1, root.GetProperty("followerCount").GetInt32()); // a count, not the follower's identity
        Assert.NotEmpty(root.GetProperty("recommendationHistory").EnumerateArray());
        Assert.NotEmpty(root.GetProperty("interactionHistory").EnumerateArray());

        // Nothing of anyone else, and no secrets of the caller's own.
        Assert.DoesNotContain(stranger.Email, text);
        Assert.DoesNotContain(m.Friend.User.Email, text);
        Assert.DoesNotContain("Yabancının yorumu", text);
        Assert.DoesNotContain("passwordHash", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tokenHash", text, StringComparison.OrdinalIgnoreCase);
        var hash = await factory.WithDbAsync(db => db.Users.Where(u => u.Id == m.Body.User.Id).Select(u => u.PasswordHash).SingleAsync());
        Assert.DoesNotContain(hash, text);

        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/users/me/export")).StatusCode);
    }
}
