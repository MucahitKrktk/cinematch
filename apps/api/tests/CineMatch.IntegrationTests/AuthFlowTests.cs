using System.Net;
using System.Net.Http.Json;
using CineMatch.Application.Auth;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static CineMatch.IntegrationTests.Infrastructure.AuthClient;

namespace CineMatch.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class AuthFlowTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task Register_sets_secure_httpOnly_refresh_cookie_and_keeps_token_out_of_body()
    {
        var response = await _client.RegisterAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (value, raw) = RefreshCookie(response);
        Assert.NotNull(value);
        Assert.Contains("httponly", raw);
        Assert.Contains("secure", raw);
        Assert.Contains("samesite=strict", raw);
        Assert.Contains("path=/api/v1/auth", raw);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("refreshToken", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(value, body);
        Assert.False((await response.ReadAsync<AuthBody>()).User.OnboardingCompleted);
    }

    [Fact]
    public async Task Refresh_rotates_the_cookie_and_reusing_an_old_token_revokes_the_session_family()
    {
        var (_, first) = await _client.RegisterSessionAsync();

        var rotated = await _client.RefreshAsync(first);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var second = RefreshCookie(rotated).Value;
        Assert.NotNull(second);
        Assert.NotEqual(first, second);

        factory.Clock.Shift(AuthService.RotationGracePeriod + TimeSpan.FromSeconds(1));
        try
        {
            var reuse = await _client.RefreshAsync(first);
            Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
            Assert.Null(RefreshCookie(reuse).Value); // stale cookie cleared

            // The legitimate (latest) token was revoked by reuse detection too.
            Assert.Equal(HttpStatusCode.Unauthorized, (await _client.RefreshAsync(second)).StatusCode);
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task Rate_limited_requests_get_problem_details_and_never_end_the_session()
    {
        var (_, cookie) = await _client.RegisterSessionAsync();
        using var limited = factory.WithWebHostBuilder(b => b
            .UseSetting("RateLimiting:CredentialsPermitLimit", "2")
            .UseSetting("RateLimiting:RefreshPermitLimit", "1"));
        var client = limited.CreateClient(new() { HandleCookies = false });

        HttpResponseMessage login = null!;
        for (var i = 0; i < 3; i++) login = await client.LoginAsync("nobody@example.com");
        Assert.Equal(HttpStatusCode.TooManyRequests, login.StatusCode);
        Assert.Equal("application/problem+json", login.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Too many requests", await login.Content.ReadAsStringAsync());
        Assert.True(login.Headers.RetryAfter?.Delta > TimeSpan.Zero);

        var refreshed = await client.RefreshAsync(cookie);
        var throttled = await client.RefreshAsync(RefreshCookie(refreshed).Value);
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        Assert.False(throttled.Headers.Contains("Set-Cookie")); // the cookie is not cleared by a 429…
        Assert.Equal(HttpStatusCode.OK, (await _client.RefreshAsync(RefreshCookie(refreshed).Value)).StatusCode); // …and still works
    }

    private Task<HttpResponseMessage> LoginWithAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });

    [Fact]
    public async Task Failed_logins_lock_the_account_for_every_address_without_revealing_whether_it_exists()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var existing = session.User.Email;
        var unknown = $"nobody-{Guid.NewGuid():N}@example.com";

        foreach (var email in new[] { existing, unknown })
        {
            for (var i = 0; i < AuthService.MaxFailedLogins; i++)
                Assert.Equal(HttpStatusCode.Unauthorized, (await LoginWithAsync(email, $"wrong-{i}")).StatusCode);

            // Locked: even the right password is refused, with the same answer for real and unknown accounts.
            var locked = await LoginWithAsync(email, "Passw0rd!");
            Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
            Assert.True(locked.Headers.RetryAfter?.Delta > TimeSpan.FromMinutes(14));
            Assert.Contains("Too many requests", await locked.Content.ReadAsStringAsync());
        }

        factory.Clock.Shift(AuthService.FailedLoginWindow + TimeSpan.FromSeconds(1));
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await LoginWithAsync(existing, "Passw0rd!")).StatusCode);
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task A_successful_login_resets_the_failure_count()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var email = session.User.Email;

        for (var i = 0; i < AuthService.MaxFailedLogins - 1; i++) await LoginWithAsync(email, "wrong");
        Assert.Equal(HttpStatusCode.OK, (await LoginWithAsync(email, "Passw0rd!")).StatusCode);
        for (var i = 0; i < AuthService.MaxFailedLogins - 1; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginWithAsync(email, "wrong")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginWithAsync(email, "Passw0rd!")).StatusCode);
    }

    [Fact]
    public async Task Parallel_failed_attempts_are_all_counted()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var email = session.User.Email;
        var existingKeys = await factory.WithDbAsync(db => db.LoginThrottles.Select(t => t.KeyHash).ToListAsync());

        // e.g. a botnet: many addresses at once against one account
        var statuses = (await Task.WhenAll(Enumerable.Range(0, 3 * AuthService.MaxFailedLogins)
            .Select(i => LoginWithAsync(email, $"wrong-{i}")))).Select(r => r.StatusCode).ToList();

        // No attempt is lost to a write conflict: every refused password was counted.
        Assert.All(statuses, s => Assert.Contains(s, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests }));
        var counted = await factory.WithDbAsync(db => db.LoginThrottles.Where(t => !existingKeys.Contains(t.KeyHash)).SingleAsync());
        Assert.Equal(statuses.Count(s => s == HttpStatusCode.Unauthorized), counted.Failures);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginWithAsync(email, "Passw0rd!")).StatusCode);
    }

    [Fact]
    public async Task Concurrent_refreshes_with_one_cookie_keep_the_session_alive()
    {
        var (_, cookie) = await _client.RegisterSessionAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => _client.RefreshAsync(cookie)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        // Every cookie handed out stays usable: a benign race is not treated as token theft.
        foreach (var issued in responses.Select(r => RefreshCookie(r).Value))
            Assert.Equal(HttpStatusCode.OK, (await _client.RefreshAsync(issued)).StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token_and_clears_the_cookie()
    {
        var (_, refreshToken) = await _client.RegisterSessionAsync();

        var logout = await _client.LogoutAsync(refreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Null(RefreshCookie(logout).Value);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.RefreshAsync(refreshToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_and_logout_without_a_cookie_fail_gracefully()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.RefreshAsync(null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.RefreshAsync("garbage")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.LogoutAsync(null)).StatusCode);
    }

    [Fact]
    public async Task Expired_access_token_is_rejected_and_the_refresh_cookie_restores_the_session()
    {
        factory.Clock.Shift(TimeSpan.FromHours(-1)); // token issued an hour ago => already expired
        try
        {
            var (session, refreshToken) = await _client.RegisterSessionAsync();
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/auth/me", session.AccessToken)).StatusCode);

            // Anonymous endpoints must not silently downgrade an expired session to a guest response.
            var home = await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);
            Assert.Equal(HttpStatusCode.Unauthorized, home.StatusCode);
            Assert.Contains("invalid_token", home.Headers.WwwAuthenticate.ToString());

            factory.Clock.Reset();
            var refreshed = await (await _client.RefreshAsync(refreshToken)).ReadAsync<AuthBody>();
            var me = await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/auth/me", refreshed.AccessToken);

            Assert.Equal(HttpStatusCode.OK, me.StatusCode);
            Assert.Equal(session.User.Id, (await me.ReadAsync<UserBody>()).Id);
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task Login_reports_onboarding_state_and_rejects_wrong_password()
    {
        var email = NewEmail();
        await _client.RegisterAsync(email);

        var login = await _client.LoginAsync(email);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.NotNull(RefreshCookie(login).Value);
        Assert.False((await login.ReadAsync<AuthBody>()).User.OnboardingCompleted);

        var wrong = await _client.PostAsync("/api/v1/auth/login",
            System.Net.Http.Json.JsonContent.Create(new { email, password = "WrongPass1" }));
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/v1/auth/me")]
    [InlineData("GET", "/api/v1/onboarding/catalog")]
    [InlineData("POST", "/api/v1/onboarding/complete")]
    public async Task Protected_endpoints_require_a_valid_access_token(string method, string url)
    {
        var anonymous = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));
        var forged = await _client.SendAuthorizedAsync(new HttpMethod(method), url, "not-a-jwt");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);
    }

    [Fact]
    public async Task Anonymous_endpoints_still_serve_guests_without_a_token()
    {
        var home = await _client.GetAsync("/api/v1/home");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
    }

    [Fact]
    public async Task Expired_failure_windows_are_purged_as_new_ones_start()
    {
        // e.g. credential spraying: every unknown email leaves a row
        for (var i = 0; i < 3; i++) await LoginWithAsync($"nobody-{Guid.NewGuid():N}@example.com", "wrong");
        factory.Clock.Shift(AuthService.FailedLoginWindow + TimeSpan.FromSeconds(1));
        try
        {
            var cutoff = factory.Clock.GetUtcNow().UtcDateTime - AuthService.FailedLoginWindow;
            Task<int> ExpiredAsync() => factory.WithDbAsync(db => db.LoginThrottles.CountAsync(t => t.WindowStartedAtUtc < cutoff));
            var before = await ExpiredAsync();
            Assert.True(before >= 3);

            await LoginWithAsync($"nobody-{Guid.NewGuid():N}@example.com", "wrong");

            Assert.Equal(Math.Max(0, before - 50), await ExpiredAsync());
        }
        finally
        {
            factory.Clock.Reset();
        }
    }
}
