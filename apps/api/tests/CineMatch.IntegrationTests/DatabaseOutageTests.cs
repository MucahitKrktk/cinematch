using System.Diagnostics;
using System.Net;
using CineMatch.IntegrationTests.Infrastructure;
using Xunit.Abstractions;

namespace CineMatch.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class DatabaseOutageTests(ApiFactory factory, ITestOutputHelper output)
{
    [Fact]
    public async Task A_hung_database_fails_requests_within_bounds_and_the_api_recovers()
    {
        // Same timeouts as the deployed connection string (docker-compose.yml, appsettings.Development.json).
        using var host = factory.WithWebHostBuilder(b =>
            b.UseSetting("ConnectionStrings:Default", factory.DatabaseConnectionString + ";Timeout=5;Command Timeout=15"));
        var client = host.CreateClient();
        var (session, _) = await client.RegisterSessionAsync();
        var email = session.User.Email;
        Assert.Equal(HttpStatusCode.OK, (await client.LoginAsync(email)).StatusCode);

        await factory.PauseDatabaseAsync();
        try
        {
            var (loginStatus, loginTime) = await TimedAsync(() => client.LoginAsync(email));
            var (libraryStatus, libraryTime) = await TimedAsync(() => client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/library", session.AccessToken));
            var (healthStatus, healthTime) = await TimedAsync(() => client.GetAsync("/health"));
            output.WriteLine($"login {loginStatus} {loginTime.TotalSeconds:F1}s, library {libraryStatus} {libraryTime.TotalSeconds:F1}s, health {healthStatus} {healthTime.TotalSeconds:F1}s");

            Assert.Equal(HttpStatusCode.InternalServerError, loginStatus);
            Assert.Equal(HttpStatusCode.InternalServerError, libraryStatus);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, healthStatus);
            // A stale pooled connection waits one command timeout (15 s, plus Npgsql's cancellation), a new one
            // one connect timeout (5 s). Retrying timeouts multiplied these (measured 39 s / 24 s before).
            Assert.True(loginTime < TimeSpan.FromSeconds(26), $"login took {loginTime}");
            Assert.True(libraryTime < TimeSpan.FromSeconds(12), $"library took {libraryTime}");
            Assert.True(healthTime < TimeSpan.FromSeconds(10), $"health took {healthTime}");
        }
        finally
        {
            await factory.UnpauseDatabaseAsync();
        }

        Assert.Equal(HttpStatusCode.OK, (await client.LoginAsync(email)).StatusCode);
        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        // The two failed requests were counted as 5xx (the unhealthy /health probe itself is not), and the counts are on /health.
        using var report = System.Text.Json.JsonDocument.Parse(await health.Content.ReadAsStringAsync());
        var operations = report.RootElement.GetProperty("checks").GetProperty("operations").GetProperty("data");
        Assert.True(operations.GetProperty("http5xx").GetInt32() >= 2, operations.ToString());
    }

    private static async Task<(HttpStatusCode, TimeSpan)> TimedAsync(Func<Task<HttpResponseMessage>> send)
    {
        var started = Stopwatch.StartNew();
        var response = await send();
        return (response.StatusCode, started.Elapsed);
    }
}
