using CineMatch.Application.Catalog;
using CineMatch.Infrastructure.Catalog;
using CineMatch.Infrastructure.Recommendations;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CineMatch.UnitTests.Infrastructure;

public sealed class CatalogSyncWorkerTests
{
    /// <summary>Every enrichment cycle fails the way an HttpClient timeout does (TaskCanceledException, nobody cancelled).</summary>
    private sealed class TimingOutSync : ICatalogSyncService
    {
        public int Cycles;
        public Task<bool> IsDiscoveryDueAsync(CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<CatalogSyncResult?> RunDiscoveryAsync(CancellationToken cancellationToken) => Task.FromResult<CatalogSyncResult?>(null);
        public Task<bool> IsTrendsDueAsync(CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<CatalogSyncResult?> RunTrendsAsync(CancellationToken cancellationToken) => Task.FromResult<CatalogSyncResult?>(null);
        public Task<CatalogSyncResult?> RunEnrichmentAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Cycles);
            throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 15 seconds elapsing.");
        }
        public Task<bool> TryEnrichNowAsync(Guid mediaId, CancellationToken cancellationToken) => Task.FromResult(false);
    }

    private sealed class CountingSnapshots : IV2SnapshotProvider
    {
        public int Refreshes;
        public V2CatalogSnapshot? Current => null;
        public void RequestRefresh() => Interlocked.Increment(ref Refreshes);
    }

    private sealed class QuietSync : ICatalogSyncService
    {
        public Task<bool> IsDiscoveryDueAsync(CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<CatalogSyncResult?> RunDiscoveryAsync(CancellationToken cancellationToken) => Task.FromResult<CatalogSyncResult?>(null);
        public Task<bool> IsTrendsDueAsync(CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<CatalogSyncResult?> RunTrendsAsync(CancellationToken cancellationToken) => Task.FromResult<CatalogSyncResult?>(null);
        public Task<CatalogSyncResult?> RunEnrichmentAsync(CancellationToken cancellationToken) => Task.FromResult<CatalogSyncResult?>(null);
        public Task<bool> TryEnrichNowAsync(Guid mediaId, CancellationToken cancellationToken) => Task.FromResult(false);
    }

    [Fact]
    public async Task A_finished_sync_cycle_asks_the_V2_snapshot_to_re_check_the_catalog()
    {
        var snapshots = new CountingSnapshots();
        var options = Options.Create(new CatalogSyncOptions { InitialDelay = TimeSpan.Zero, PollInterval = TimeSpan.FromMilliseconds(20) });
        using var worker = new CatalogSyncWorker(new QuietSync(), new CatalogProviderSelection(CatalogProviderKind.Tmdb), options, snapshots, NullLogger<CatalogSyncWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        for (var i = 0; i < 100 && Volatile.Read(ref snapshots.Refreshes) < 2; i++) await Task.Delay(20);
        await worker.StopAsync(CancellationToken.None);

        Assert.True(snapshots.Refreshes >= 2);
    }

    [Fact]
    public async Task A_provider_timeout_in_a_cycle_never_stops_the_worker_or_the_host()
    {
        var sync = new TimingOutSync();
        var options = Options.Create(new CatalogSyncOptions { InitialDelay = TimeSpan.Zero, PollInterval = TimeSpan.FromMilliseconds(20) });
        using var worker = new CatalogSyncWorker(sync, new CatalogProviderSelection(CatalogProviderKind.Tmdb), options, new CountingSnapshots(), NullLogger<CatalogSyncWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        for (var i = 0; i < 100 && Volatile.Read(ref sync.Cycles) < 3; i++) await Task.Delay(20);

        Assert.True(sync.Cycles >= 3, $"worker stopped after {sync.Cycles} cycle(s)");
        Assert.False(worker.ExecuteTask!.IsCompleted); // still running: an unhandled exception would fault it and stop the host
        await worker.StopAsync(CancellationToken.None);
        Assert.True(worker.ExecuteTask.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task Failed_sync_cycles_are_counted_for_the_health_check()
    {
        var sync = new TimingOutSync();
        var signals = new CineMatch.Infrastructure.Observability.OperationalSignals(TimeProvider.System);
        var options = Options.Create(new CatalogSyncOptions { InitialDelay = TimeSpan.Zero, PollInterval = TimeSpan.FromMilliseconds(20) });
        using var worker = new CatalogSyncWorker(sync, new CatalogProviderSelection(CatalogProviderKind.Tmdb), options, new CountingSnapshots(), NullLogger<CatalogSyncWorker>.Instance, signals);

        await worker.StartAsync(CancellationToken.None);
        for (var i = 0; i < 100 && Volatile.Read(ref sync.Cycles) < 3; i++) await Task.Delay(20);
        await worker.StopAsync(CancellationToken.None);

        Assert.True(signals.Count(CineMatch.Application.Abstractions.OperationalSignal.WorkerFailure, TimeSpan.FromMinutes(5)) >= 3);
    }
}
