using System.Threading.Channels;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>
/// Hosts the V2 snapshot lifecycle. Startup does not wait for it: the host is up immediately and the first snapshot appears when the
/// build finishes (until then shadow comparisons are skipped). After that the catalog version is probed every
/// <see cref="SnapshotOptions.CheckInterval"/> and whenever a catalog sync asks (<see cref="RequestRefresh"/>); a failed build retries with
/// backoff while the last good snapshot keeps serving. Follows <c>Recommendations:Shadow:Enabled</c> live: off means no build and no memory
/// (an existing snapshot is released within moments of switching off).
/// </summary>
public sealed class V2SnapshotService : BackgroundService, IV2SnapshotProvider
{
    private readonly IOptionsMonitor<ShadowOptions> _shadow;
    private readonly IDisposable? _changeSubscription;
    private static readonly TimeSpan DisabledPoll = TimeSpan.FromSeconds(10);
    private readonly IOptions<SnapshotOptions> _options;
    private readonly ILogger<V2SnapshotService> _logger;
    private readonly V2SnapshotManager _manager;
    private readonly Channel<bool> _requests = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public V2SnapshotService(
        IServiceScopeFactory scopes, IOptionsMonitor<ShadowOptions> shadow, IOptions<SnapshotOptions> options, TimeProvider timeProvider, ILogger<V2SnapshotService> logger)
    {
        _shadow = shadow;
        _changeSubscription = shadow.OnChange(_ => _requests.Writer.TryWrite(true)); // wake the loop when the flag flips
        _options = options;
        _logger = logger;
        _manager = new V2SnapshotManager(
            async ct =>
            {
                await using var scope = scopes.CreateAsyncScope();
                return await V2SnapshotBuilder.ProbeVersionAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), ct);
            },
            async ct =>
            {
                await using var scope = scopes.CreateAsyncScope();
                return await V2SnapshotBuilder.BuildAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), EngineV2Options.Default, ct);
            },
            timeProvider,
            logger);
    }

    public V2CatalogSnapshot? Current => _manager.Current;

    public V2SnapshotManager Manager => _manager;

    public void RequestRefresh() => _requests.Writer.TryWrite(true);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield(); // never delay host startup
        var settings = _options.Value;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (!_shadow.CurrentValue.Enabled)
                {
                    // Off (at startup or switched off later): no snapshot is built, an existing one is released, memory goes back.
                    if (_manager.Current is not null)
                    {
                        _manager.Clear();
                        _logger.LogInformation("V2 shadow is disabled: the catalog snapshot was released");
                    }
                    await WaitForRequestOrAsync(DisabledPoll, stoppingToken);
                    continue;
                }

                var outcome = await _manager.RefreshAsync(stoppingToken);
                var delay = outcome == SnapshotRefreshOutcome.Failed ? Backoff(settings, _manager.ConsecutiveFailures) : settings.CheckInterval;
                await WaitForRequestOrAsync(delay, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // shutting down: an in-flight build was cancelled, the current snapshot was never touched
        }
    }

    public override void Dispose()
    {
        _changeSubscription?.Dispose();
        base.Dispose();
    }

    public static TimeSpan Backoff(SnapshotOptions settings, int consecutiveFailures)
    {
        var factor = Math.Pow(2, Math.Clamp(consecutiveFailures - 1, 0, 16));
        var delay = TimeSpan.FromTicks((long)Math.Min(settings.MaxRetryDelay.Ticks, settings.RetryDelay.Ticks * factor));
        return delay;
    }

    private async Task WaitForRequestOrAsync(TimeSpan delay, CancellationToken stoppingToken)
    {
        using var wake = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        wake.CancelAfter(delay);
        try
        {
            await _requests.Reader.ReadAsync(wake.Token);
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            // the interval elapsed: probe again
        }
    }
}
