using CineMatch.Api.Infrastructure;
using CineMatch.Application.Abstractions;
using CineMatch.Infrastructure.Observability;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace CineMatch.IntegrationTests;

/// <summary>Release-gate checks that need no database: production configuration, operational health, fail-fast startup.</summary>
public sealed class ReleaseGateTests
{
    private static Dictionary<string, string?> Good() => new()
    {
        ["Account:PublicWebUrl"] = "https://cinematch.example.com",
        ["AuthCookie:Secure"] = "true",
        ["ForwardedHeaders:KnownNetworks:0"] = "172.16.0.0/12",
        ["Jwt:SigningKey"] = "xK3v9Qm2LpR8sT5wYz1BnC6dFgH4jA7eU0iOaPq/ZxWc",
        ["Email:Host"] = "smtp.example.com",
        ["Email:FromAddress"] = "no-reply@cinematch.example.com",
        ["Tmdb:ReadAccessToken"] = "eyJ-not-a-real-token",
        ["Catalog:AllowDevelopmentCatalog"] = "false",
    };

    private static ProductionConfiguration.Result Evaluate(Action<Dictionary<string, string?>>? tweak = null)
    {
        var values = Good();
        tweak?.Invoke(values);
        return ProductionConfiguration.Evaluate(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
    }

    [Fact]
    public void A_complete_https_configuration_has_no_errors_and_no_warnings()
    {
        var result = Evaluate();
        Assert.Empty(result.Errors);
        Assert.Empty(result.Warnings);
    }

    public static TheoryData<string, Action<Dictionary<string, string?>>> Fatal => new()
    {
        { "PublicWebUrl", v => v.Remove("Account:PublicWebUrl") },
        { "PublicWebUrl", v => v["Account:PublicWebUrl"] = "not a url" },
        { "PublicWebUrl", v => v["Account:PublicWebUrl"] = "ftp://cinematch.example.com" },
        { "https address on localhost", v => v["Account:PublicWebUrl"] = "https://localhost" },
        { "AuthCookie:Secure is false while", v => v["AuthCookie:Secure"] = "false" },
        { "KnownNetworks is empty", v => v.Remove("ForwardedHeaders:KnownNetworks:0") },
        { "placeholder", v => v["Jwt:SigningKey"] = new string('k', 64) },
        { "placeholder", v => v["Jwt:SigningKey"] = "" },
        { "\"*\"", v => v["Cors:AllowedOrigins:0"] = "*" },
        { "half configured", v => v.Remove("Email:FromAddress") },
        { "half configured", v => v.Remove("Email:Host") },
        { "AllowDevelopmentCatalog is true", v => { v["Catalog:AllowDevelopmentCatalog"] = "true"; v.Remove("Tmdb:ReadAccessToken"); } },
    };

    [Theory]
    [MemberData(nameof(Fatal))]
    public void Critical_gaps_are_errors_that_stop_startup(string expected, Action<Dictionary<string, string?>> tweak) =>
        Assert.Contains(Evaluate(tweak).Errors, e => e.Contains(expected, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Softer_gaps_are_warnings_not_errors()
    {
        var local = Evaluate(v =>
        {
            v["Account:PublicWebUrl"] = "http://localhost:8088"; // the compose smoke address
            v.Remove("Email:Host");
            v.Remove("Email:FromAddress");
            v.Remove("Tmdb:ReadAccessToken");
            v["Database:ApplyMigrationsOnStartup"] = "true";
            v["Recommendations:Shadow:Enabled"] = "true";
            v["Recommendations:Shadow:SampleRate"] = "0.01";
        });

        Assert.Empty(local.Errors);
        Assert.Contains(local.Warnings, w => w.Contains("not https"));
        Assert.Contains(local.Warnings, w => w.Contains("E-mail is not configured"));
        Assert.Contains(local.Warnings, w => w.Contains("TMDB credentials"));
        Assert.Contains(local.Warnings, w => w.Contains("ApplyMigrationsOnStartup"));
        Assert.Contains(local.Warnings, w => w.Contains("Shadow is ENABLED"));
    }

    [Fact]
    public void Shadow_is_off_by_default_and_the_shipped_defaults_do_not_enable_it()
    {
        var shipped = new ConfigurationBuilder().AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json")).Build();

        Assert.False(shipped.GetValue<bool>("Recommendations:Shadow:Enabled"));
        Assert.True(shipped.GetValue<double>("Recommendations:Shadow:SampleRate") <= 0.05); // a small cohort, never "everyone"
        Assert.True(shipped.GetValue<bool>("Recommendations:Impressions:Enabled")); // measurement is on; V2 is not
        Assert.False(shipped.GetValue("Catalog:AllowDevelopmentCatalog", false));
        Assert.True(shipped.GetValue("AuthCookie:Secure", false)); // secure unless explicitly relaxed
        Assert.False(shipped.GetValue("Database:ApplyMigrationsOnStartup", true));
    }

    [Fact]
    public void A_production_host_with_unsafe_configuration_refuses_to_start()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("ConnectionStrings:Default", "Host=localhost;Database=none;Username=x;Password=x");
            b.UseSetting("Jwt:SigningKey", "xK3v9Qm2LpR8sT5wYz1BnC6dFgH4jA7eU0iOaPq/ZxWc");
            b.UseSetting("Catalog:Sync:Enabled", "false");
            // no Account:PublicWebUrl, nothing about proxies: unsafe for a deployed API
        });

        var error = Record.Exception(() => factory.CreateClient());

        Assert.NotNull(error);
        Assert.Contains("Startup configuration is not safe", error!.ToString());
        Assert.Contains("Account:PublicWebUrl", error.ToString());
    }

    // ---- operational health -------------------------------------------------------------------------

    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private static async Task<HealthCheckResult> CheckAsync(OperationalSignals signals) =>
        await new OperationalHealthCheck(signals, Options.Create(new ObservabilityOptions())).CheckHealthAsync(new HealthCheckContext());

    [Fact]
    public async Task Health_is_degraded_when_a_kind_of_failure_reaches_its_threshold_and_recovers_as_the_window_passes()
    {
        var clock = new FakeClock();
        var signals = new OperationalSignals(clock);

        Assert.Equal(HealthStatus.Healthy, (await CheckAsync(signals)).Status);

        for (var i = 0; i < 9; i++) signals.Record(OperationalSignal.Http5xx);
        Assert.Equal(HealthStatus.Healthy, (await CheckAsync(signals)).Status); // below the threshold of 10

        signals.Record(OperationalSignal.Http5xx);
        var degraded = await CheckAsync(signals);
        Assert.Equal(HealthStatus.Degraded, degraded.Status); // never Unhealthy: a container is not restarted for failures
        Assert.Equal(10, degraded.Data["http5xx"]);
        Assert.Contains("http5xx", degraded.Description);

        clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal(HealthStatus.Healthy, (await CheckAsync(signals)).Status);
    }

    [Theory]
    [InlineData(OperationalSignal.WorkerFailure, 3, "workerFailures")]
    [InlineData(OperationalSignal.ProviderFailure, 10, "providerFailures")]
    [InlineData(OperationalSignal.EmailFailure, 3, "emailFailures")]
    public async Task Every_failure_kind_trips_its_own_threshold(OperationalSignal kind, int threshold, string name)
    {
        var signals = new OperationalSignals(new FakeClock());
        for (var i = 0; i < threshold; i++) signals.Record(kind);

        var result = await CheckAsync(signals);

        Assert.Equal(HealthStatus.Degraded, result.Status);
        Assert.Contains(name, result.Description);
    }
}
