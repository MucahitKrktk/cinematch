using CineMatch.Application.Abstractions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace CineMatch.Api.Infrastructure;

/// <summary>"Observability:*" thresholds. Defaults suit a small single-instance deployment.</summary>
public sealed class ObservabilityOptions
{
    public const string SectionName = "Observability";

    /// <summary>How far back failures count.</summary>
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(15);

    public int MaxHttp5xx { get; set; } = 10;
    public int MaxWorkerFailures { get; set; } = 3;
    public int MaxProviderFailures { get; set; } = 10;
    public int MaxEmailFailures { get; set; } = 3;
}

/// <summary>
/// Turns recent failures into a health status: Degraded (never Unhealthy, so a container is not restarted for it) when any kind
/// reaches its threshold within the window. The counts are always reported, so a monitor can also chart them.
/// </summary>
public sealed class OperationalHealthCheck(IOperationalSignals signals, IOptions<ObservabilityOptions> options) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var o = options.Value;
        var checks = new (OperationalSignal Signal, string Name, int Max)[]
        {
            (OperationalSignal.Http5xx, "http5xx", o.MaxHttp5xx),
            (OperationalSignal.WorkerFailure, "workerFailures", o.MaxWorkerFailures),
            (OperationalSignal.ProviderFailure, "providerFailures", o.MaxProviderFailures),
            (OperationalSignal.EmailFailure, "emailFailures", o.MaxEmailFailures),
        };

        var data = new Dictionary<string, object> { ["windowMinutes"] = (int)o.Window.TotalMinutes };
        var tripped = new List<string>();
        foreach (var (signal, name, max) in checks)
        {
            var count = signals.Count(signal, o.Window);
            data[name] = count;
            if (count >= max) tripped.Add($"{name} {count}");
        }

        return Task.FromResult(tripped.Count == 0
            ? HealthCheckResult.Healthy($"No failure spike in the last {(int)o.Window.TotalMinutes} min.", data)
            : HealthCheckResult.Degraded($"Failures in the last {(int)o.Window.TotalMinutes} min: {string.Join(", ", tripped)}.", data: data));
    }
}
