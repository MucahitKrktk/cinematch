using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace CineMatch.IntegrationTests;

/// <summary>
/// The release gate for access control: every endpoint is either protected or deliberately public (an explicit list), every
/// protected endpoint refuses anonymous callers, and forged credentials are refused. A new endpoint that forgets [Authorize]
/// breaks the first test instead of shipping.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class SecurityRegressionTests(ApiFactory factory)
{
    /// <summary>Endpoints that are public on purpose. Adding one here is a decision, not an accident.</summary>
    private static readonly string[] PublicEndpoints =
    [
        "POST api/v1/auth/register", "POST api/v1/auth/login", "POST api/v1/auth/refresh", "POST api/v1/auth/logout",
        "POST api/v1/auth/forgot-password", "POST api/v1/auth/reset-password",
        "GET api/v1/catalog", "GET api/v1/catalog/facets", "GET api/v1/search",
        "GET api/v1/home",
        "GET api/v1/media/{id:guid}", "GET api/v1/media/{id:guid}/similar", "GET api/v1/media/{id:guid}/availability",
        "GET api/v1/media/{mediaId:guid}/community", "GET api/v1/media/{mediaId:guid}/reviews",
        // Catalog extras shown on public pages: the trailer of a title and a cast/crew member's page.
        "GET api/v1/media/{id:guid}/trailer", "GET api/v1/people/{id:guid}",
        // A list its owner chose to share by link (a private one answers 404 here, like a missing one).
        "GET api/v1/lists/shared/{id:guid}",
        "GET api/v1/trends",
        "POST api/v1/recommendations/tonight",
        // Public pages and crawl files (served at the site root through the web proxy): crawlers are anonymous by nature.
        "GET film/{slugAndId}", "HEAD film/{slugAndId}", "GET dizi/{slugAndId}", "HEAD dizi/{slugAndId}", "GET movie/{slugAndId}", "HEAD movie/{slugAndId}",
        "GET robots.txt", "HEAD robots.txt", "GET sitemap.xml", "HEAD sitemap.xml", "GET sitemap-pages.xml", "HEAD sitemap-pages.xml",
        "GET sitemap-films-{page:int}.xml", "HEAD sitemap-films-{page:int}.xml", "GET sitemap-series-{page:int}.xml", "HEAD sitemap-series-{page:int}.xml",
    ];

    private readonly HttpClient _client = factory.CreateApiClient();

    private sealed record Route(string Method, string Template, bool Protected);

    private List<Route> Routes()
    {
        var routes = new List<Route>();
        foreach (var endpoint in factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>())
        {
            if (endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is null) continue;
            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [];
            var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            var requiresAuth = !anonymous && endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0;
            foreach (var method in methods)
                routes.Add(new Route(method, endpoint.RoutePattern.RawText!.TrimStart('/'), requiresAuth));
        }
        return routes;
    }

    private static string Fill(string template) =>
        System.Text.RegularExpressions.Regex.Replace(template, @"\{(\w+)(:guid)?\??\}", m => m.Groups[2].Success ? Guid.NewGuid().ToString() : "x");

    [Fact]
    public void Every_endpoint_is_protected_unless_it_is_on_the_explicit_public_list()
    {
        var routes = Routes();
        Assert.True(routes.Count > 40, $"only {routes.Count} controller endpoints found; route discovery broke");

        var unprotected = routes.Where(r => !r.Protected).Select(r => $"{r.Method} {r.Template}").Order().ToList();
        Assert.Equal(PublicEndpoints.Order(), unprotected);
    }

    [Fact]
    public async Task Protected_endpoints_refuse_anonymous_callers_with_401()
    {
        var failures = new List<string>();
        foreach (var route in Routes().Where(r => r.Protected))
        {
            var request = new HttpRequestMessage(new HttpMethod(route.Method), "/" + Fill(route.Template));
            if (route.Method is "POST" or "PUT" or "PATCH" or "DELETE") request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            var response = await _client.SendAsync(request);
            if (response.StatusCode != HttpStatusCode.Unauthorized) failures.Add($"{route.Method} {route.Template} → {(int)response.StatusCode}");
        }

        Assert.Empty(failures);
    }

    [Fact]
    public async Task Forged_expired_and_malformed_bearer_tokens_are_refused_even_on_public_endpoints()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var real = new JwtSecurityTokenHandler().ReadJwtToken(session.AccessToken);
        var claims = real.Claims.Where(c => c.Type is "sub" or "email" or "name").ToList();

        string Sign(SecurityKey key, string alg, DateTime? expires = null) => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            real.Issuer, real.Audiences.First(), claims, notBefore: DateTime.UtcNow.AddMinutes(-30), expires: expires ?? DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(key, alg)));

        var wrongKey = Sign(new SymmetricSecurityKey(Encoding.UTF8.GetBytes("a-completely-different-signing-key-of-sufficient-length-1234")), SecurityAlgorithms.HmacSha256);
        var tampered = string.Join('.', session.AccessToken.Split('.').Select((part, i) => i == 1 ? Convert.ToBase64String(Encoding.UTF8.GetBytes("""{"sub":"00000000-0000-0000-0000-000000000001"}""")).TrimEnd('=').Replace('+', '-').Replace('/', '_') : part));
        var unsigned = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(real.Issuer, real.Audiences.First(), claims, expires: DateTime.UtcNow.AddMinutes(10)));
        var noneAlg = unsigned.Substring(0, unsigned.LastIndexOf('.') + 1); // header says alg=none, empty signature

        foreach (var (name, token) in new[] { ("wrong key", wrongKey), ("tampered payload", tampered), ("alg none", noneAlg), ("garbage", "not.a.jwt"), ("empty parts", "..") })
        {
            foreach (var url in new[] { "/api/v1/library", "/api/v1/home" }) // a protected and a public endpoint
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                Assert.True((await _client.SendAsync(request)).StatusCode == HttpStatusCode.Unauthorized, $"{name} on {url}");
            }
        }

        // The genuine token still works (the checks above did not just break everything).
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/library", session.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task A_token_for_a_member_cannot_read_another_members_private_data()
    {
        var (alice, _) = await _client.RegisterSessionAsync();
        var (bob, _) = await _client.RegisterSessionAsync();

        // Library, profile and lists are always "the caller's own": nothing in the API takes a user id for them.
        var aliceLibrary = await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/library", alice.AccessToken);
        var bobProfile = await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/profile", bob.AccessToken);
        var aliceMe = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/auth/me", alice.AccessToken)).Content.ReadAsStringAsync();
        Assert.Contains(alice.User.Id.ToString(), aliceMe);
        Assert.DoesNotContain(alice.User.Email, await bobProfile.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, aliceLibrary.StatusCode);

        // A guessed or someone else's list id is a 404 (see ListsTests for the full matrix), and export contains only the caller.
        var export = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/users/me/export", bob.AccessToken)).Content.ReadAsStringAsync();
        Assert.DoesNotContain(alice.User.Email, export);
        Assert.DoesNotContain(alice.User.Id.ToString(), export);
    }

    [Fact]
    public async Task Cross_origin_requests_get_no_cors_grant_and_errors_carry_no_internals()
    {
        var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/v1/auth/login");
        preflight.Headers.Add("Origin", "https://evil.example.com");
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        var cors = await _client.SendAsync(preflight);
        Assert.False(cors.Headers.Contains("Access-Control-Allow-Origin"));

        var simple = new HttpRequestMessage(HttpMethod.Get, "/api/v1/home");
        simple.Headers.Add("Origin", "https://evil.example.com");
        Assert.False((await _client.SendAsync(simple)).Headers.Contains("Access-Control-Allow-Origin"));

        var malformed = await _client.PostAsync("/api/v1/auth/login", new StringContent("{ not json", Encoding.UTF8, "application/json"));
        var body = await malformed.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.DoesNotContain("System.", body);
        Assert.DoesNotContain("   at ", body); // no stack trace

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/swagger/index.html")).StatusCode); // API docs exist only in Development
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/v1/does-not-exist")).StatusCode);
    }

    [Fact]
    public async Task The_login_cookie_flags_and_per_account_lockout_still_hold()
    {
        var email = AuthClient.NewEmail();
        var registered = await _client.RegisterAsync(email);
        var (_, raw) = AuthClient.RefreshCookie(registered);
        Assert.Contains("httponly", raw);
        Assert.Contains("secure", raw);
        Assert.Contains("samesite=strict", raw);

        for (var i = 0; i < CineMatch.Application.Auth.AuthService.MaxFailedLogins; i++)
            await _client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "Wrong-pass1" });
        Assert.Equal(HttpStatusCode.TooManyRequests, (await _client.LoginAsync(email)).StatusCode);
    }
}
