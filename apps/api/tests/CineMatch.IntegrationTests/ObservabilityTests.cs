using System.Net.Http.Json;
using System.Text.Json;
using CineMatch.Application.Abstractions.Email;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CineMatch.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class ObservabilityTests(ApiFactory factory)
{
    private sealed class BrokenMailServer : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) => throw new InvalidOperationException("smtp is down");
    }

    private static async Task<JsonElement> OperationsAsync(HttpClient client)
    {
        var response = await client.GetAsync("/health");
        using var report = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return report.RootElement.Clone();
    }

    [Fact]
    public async Task Mail_that_cannot_be_sent_shows_up_on_health_as_a_degraded_status_with_counts()
    {
        using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.RemoveAll<IEmailSender>();
            s.AddSingleton<IEmailSender, BrokenMailServer>();
        }));
        var client = host.CreateClient();
        var healthy = await OperationsAsync(client);
        Assert.Equal(0, healthy.GetProperty("checks").GetProperty("operations").GetProperty("data").GetProperty("emailFailures").GetInt32());

        // Three different members forgot their password (one reset mail per account per 2 minutes), and the mail server is down.
        for (var i = 0; i < 3; i++)
        {
            var email = AuthClient.NewEmail();
            await client.PostAsJsonAsync("/api/v1/auth/register", new { email, displayName = "Posta", password = "Passw0rd!" });
            var forgot = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
            Assert.Equal(System.Net.HttpStatusCode.Accepted, forgot.StatusCode); // the member sees nothing wrong, by design
        }

        JsonElement report = default;
        for (var attempt = 0; attempt < 100; attempt++) // the outbox is asynchronous
        {
            report = await OperationsAsync(client);
            if (report.GetProperty("checks").GetProperty("operations").GetProperty("data").GetProperty("emailFailures").GetInt32() >= 3) break;
            await Task.Delay(50);
        }

        var operations = report.GetProperty("checks").GetProperty("operations");
        Assert.Equal(3, operations.GetProperty("data").GetProperty("emailFailures").GetInt32());
        Assert.Equal("Degraded", operations.GetProperty("status").GetString());
        Assert.Equal("Degraded", report.GetProperty("status").GetString()); // the overall status an uptime monitor reads
        Assert.Contains("emailFailures", operations.GetProperty("description").GetString());
        Assert.Equal("Healthy", report.GetProperty("checks").GetProperty("database").GetProperty("status").GetString()); // only the mail is the problem
    }

    [Fact]
    public async Task Health_reports_each_dependency_separately_and_stays_200_when_only_degraded()
    {
        var client = factory.CreateApiClient();

        var response = await client.GetAsync("/health");
        using var report = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var checks = report.RootElement.GetProperty("checks");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode); // Healthy and Degraded both answer 200; only Unhealthy (database down) is 503
        Assert.Equal(["catalog", "database", "operations"], checks.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal("Healthy", checks.GetProperty("database").GetProperty("status").GetString());
    }
}
