using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CineMatch.IntegrationTests.Infrastructure;

public sealed record UserBody(Guid Id, string Email, string DisplayName, bool OnboardingCompleted);

public sealed record AuthBody(string AccessToken, DateTime AccessTokenExpiresAtUtc, UserBody User);

/// <summary>Thin HTTP helpers mirroring what the web client does.</summary>
public static class AuthClient
{
    public const string CookieName = "cinematch_rt";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    public static Task<HttpResponseMessage> RegisterAsync(this HttpClient client, string? email = null) =>
        client.PostAsJsonAsync("/api/v1/auth/register", new { email = email ?? NewEmail(), displayName = "Test", password = "Passw0rd!" });

    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email) =>
        client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "Passw0rd!" });

    public static Task<HttpResponseMessage> RefreshAsync(this HttpClient client, string? refreshToken) =>
        client.SendAsync(WithCookie(HttpMethod.Post, "/api/v1/auth/refresh", refreshToken));

    public static Task<HttpResponseMessage> LogoutAsync(this HttpClient client, string? refreshToken) =>
        client.SendAsync(WithCookie(HttpMethod.Post, "/api/v1/auth/logout", refreshToken));

    public static Task<HttpResponseMessage> SendAuthorizedAsync(
        this HttpClient client, HttpMethod method, string url, string accessToken, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null) request.Content = JsonContent.Create(body, options: Json);
        return client.SendAsync(request);
    }

    public static async Task<(AuthBody Body, string RefreshToken)> RegisterSessionAsync(this HttpClient client)
    {
        var response = await client.RegisterAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadAsync<AuthBody>(), RefreshCookie(response).Value!);
    }

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;

    /// <summary>Parsed refresh Set-Cookie header: value is null when the cookie is being cleared.</summary>
    public static (string? Value, string Raw) RefreshCookie(HttpResponseMessage response)
    {
        var raw = response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.Single(v => v.StartsWith(CookieName + "=", StringComparison.Ordinal))
            : throw new InvalidOperationException("No refresh cookie was set.");
        var value = raw[(CookieName.Length + 1)..raw.IndexOf(';')];
        return (value.Length == 0 ? null : value, raw.ToLowerInvariant());
    }

    private static HttpRequestMessage WithCookie(HttpMethod method, string url, string? refreshToken)
    {
        var request = new HttpRequestMessage(method, url);
        if (refreshToken is not null) request.Headers.Add("Cookie", $"{CookieName}={refreshToken}");
        return request;
    }
}
