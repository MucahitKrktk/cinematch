using System.Diagnostics;
using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Application.Catalog;

public sealed record CatalogSyncResult(
    CatalogSyncKind Kind,
    string Provider,
    CatalogSyncStatus Status,
    int PagesProcessed,
    int Inserted,
    int Updated,
    int Skipped,
    int Failures,
    TimeSpan Duration);

public interface ICatalogSyncService
{
    /// <summary>Imports/refreshes all configured discovery pools. Null when no provider is configured or another worker holds the lock.</summary>
    Task<CatalogSyncResult?> RunDiscoveryAsync(CancellationToken cancellationToken);

    /// <summary>Fetches full details for the most wanted titles (requested first, then never enriched, then stale).</summary>
    Task<CatalogSyncResult?> RunEnrichmentAsync(CancellationToken cancellationToken);

    Task<bool> IsDiscoveryDueAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Imports the provider's trending lists into <c>media_trends</c> (new titles enter the catalog like discovery).
    /// A list is replaced only when all its pages arrived; otherwise the previous snapshot stays. Null when not applicable.
    /// </summary>
    Task<CatalogSyncResult?> RunTrendsAsync(CancellationToken cancellationToken);

    Task<bool> IsTrendsDueAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Bounded, failure-safe details fetch for one title (e.g. an opened detail page). Always flags the title for
    /// background enrichment first, so a timeout or provider outage only defers the data. Returns true when details were applied.
    /// </summary>
    Task<bool> TryEnrichNowAsync(Guid mediaId, CancellationToken cancellationToken);
}

/// <summary>Provider → sync → PostgreSQL. Idempotent, lock-protected, resilient to partial provider failure.</summary>
public sealed class CatalogSyncService(
    IEnumerable<IMovieMetadataProvider> providers,
    IServiceScopeFactory scopeFactory,
    IDistributedLock distributedLock,
    IOptions<CatalogSyncOptions> options,
    TimeProvider timeProvider,
    ILogger<CatalogSyncService> logger,
    IOperationalSignals? signals = null) : ICatalogSyncService
{
    private readonly IMovieMetadataProvider? _provider = providers.FirstOrDefault();
    private readonly CatalogSyncOptions _options = options.Value;

    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public Task<bool> IsDiscoveryDueAsync(CancellationToken cancellationToken) =>
        IsDueAsync(CatalogSyncKind.Discovery, _options.DiscoveryInterval, cancellationToken);

    public Task<bool> IsTrendsDueAsync(CancellationToken cancellationToken) =>
        _provider is { TrendPools.Count: > 0 } ? IsDueAsync(CatalogSyncKind.Trends, _options.TrendsInterval, cancellationToken) : Task.FromResult(false);

    private async Task<bool> IsDueAsync(CatalogSyncKind kind, TimeSpan interval, CancellationToken cancellationToken)
    {
        if (_provider is null) return false;
        var since = UtcNow - interval;
        return !await WithDbAsync(db => db.CatalogSyncRuns.AnyAsync(r =>
            r.Kind == kind && r.Provider == _provider.Name && r.StartedAtUtc >= since
            && (r.Status == CatalogSyncStatus.Succeeded || r.Status == CatalogSyncStatus.PartiallyFailed), cancellationToken));
    }

    public async Task<CatalogSyncResult?> RunDiscoveryAsync(CancellationToken cancellationToken)
    {
        if (_provider is not { } provider) return null;
        await using var lease = await distributedLock.TryAcquireAsync($"catalog-discovery:{provider.Name}", cancellationToken);
        if (lease is null)
        {
            logger.LogInformation("Catalog discovery for {Provider} skipped: another worker holds the lock", provider.Name);
            return null;
        }

        return await RunAsync(CatalogSyncKind.Discovery, provider, async (run, consecutive, ct) =>
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pool in provider.DiscoveryPools)
            {
                for (var page = 1; page <= pool.MaxPages; page++)
                {
                    ct.ThrowIfCancellationRequested();
                    var result = await AttemptAsync(run, consecutive, $"{pool.Name} page {page}", () => provider.GetPageAsync(pool, page, ct), ct);
                    if (result is null)
                    {
                        if (consecutive.Exceeded) return;
                        continue;
                    }

                    // The same title often appears in several pools/pages: process it once per run.
                    var fresh = result.Items.Where(i => seen.Add(i.ExternalId)).ToList();
                    var counts = await AttemptAsync(run, consecutive, $"{pool.Name} page {page} write", () => WriteAsync(provider.Name, fresh, ct), ct);
                    if (counts is not null)
                    {
                        run.RecordBatch(counts.Inserted, counts.Updated, counts.Skipped + result.Skipped + (result.Items.Count - fresh.Count));
                        logger.LogDebug(
                            "Catalog {Pool} page {Page}/{TotalPages}: {Inserted} inserted, {Updated} updated",
                            pool.Name, page, result.TotalPages, counts.Inserted, counts.Updated);
                    }
                    else if (consecutive.Exceeded) return;

                    if (page >= result.TotalPages) break;
                }
            }
        }, cancellationToken);
    }

    public async Task<CatalogSyncResult?> RunTrendsAsync(CancellationToken cancellationToken)
    {
        if (_provider is not { TrendPools.Count: > 0 } provider) return null;
        await using var lease = await distributedLock.TryAcquireAsync($"catalog-trends:{provider.Name}", cancellationToken);
        if (lease is null) return null;

        return await RunAsync(CatalogSyncKind.Trends, provider, async (run, consecutive, ct) =>
        {
            var written = new HashSet<string>(StringComparer.Ordinal);
            foreach (var trend in provider.TrendPools)
            {
                var ranked = new List<ProviderMedia>();
                var complete = true;
                for (var page = 1; page <= trend.Pool.MaxPages; page++)
                {
                    ct.ThrowIfCancellationRequested();
                    var result = await AttemptAsync(run, consecutive, $"{trend.Pool.Name} page {page}", () => provider.GetPageAsync(trend.Pool, page, ct), ct);
                    // Titles shared by several lists are written once per run; every list keeps its own order.
                    var fresh = result?.Items.Where(i => written.Add(i.ExternalId)).ToList();
                    var counts = fresh is null ? null
                        : await AttemptAsync(run, consecutive, $"{trend.Pool.Name} page {page} write", () => WriteAsync(provider.Name, fresh, ct), ct);
                    if (result is null || counts is null)
                    {
                        complete = false; // a partial list would show wrong ranks: keep the previous snapshot
                        if (consecutive.Exceeded) return;
                        break;
                    }

                    run.RecordBatch(counts.Inserted, counts.Updated, counts.Skipped + result.Skipped + (result.Items.Count - fresh!.Count));
                    ranked.AddRange(result.Items);
                    if (page >= result.TotalPages) break;
                }

                if (!complete) continue;
                var listed = await AttemptAsync(run, consecutive, $"{trend.Pool.Name} snapshot", () => WithScopeAsync(s =>
                    s.GetRequiredService<CatalogBatchWriter>().ReplaceTrendAsync(provider.Name, trend.Window, trend.Scope, ranked, ct)), ct);
                if (listed is not null) logger.LogDebug("Trend list {Pool}: {Count} titles", trend.Pool.Name, listed.Ranked);
                else if (consecutive.Exceeded) return;
            }
        }, cancellationToken);
    }

    public async Task<CatalogSyncResult?> RunEnrichmentAsync(CancellationToken cancellationToken)
    {
        if (_provider is not { } provider) return null;
        await using var lease = await distributedLock.TryAcquireAsync($"catalog-enrichment:{provider.Name}", cancellationToken);
        if (lease is null) return null;

        var staleBefore = UtcNow - _options.DetailsMaxAge;
        var name = provider.Name;
        var candidates = await WithDbAsync(db => db.Media
            .Where(m => m.ExternalIds.Any(e => e.Provider == name))
            // Details applied by another provider (e.g. the development catalog before TMDB was configured) are not current.
            .Where(m => m.EnrichmentRequestedAtUtc != null || m.DetailsSyncedAtUtc == null || m.DetailsSyncedAtUtc < staleBefore || m.DetailsProvider != name
                // Complete, but fetched before "people also liked" was stored: filled in after everything more urgent.
                || m.SimilarSyncedAtUtc == null)
            .OrderBy(m => m.EnrichmentRequestedAtUtc == null)
            .ThenBy(m => m.DetailsSyncedAtUtc != null)
            .ThenByDescending(m => m.Popularity)
            .ThenBy(m => m.Id)
            .Take(_options.EnrichmentBatchSize)
            .Select(m => new { m.Id, ExternalId = m.ExternalIds.Where(e => e.Provider == name).Select(e => e.ExternalId).First() })
            .ToListAsync(cancellationToken));
        if (candidates.Count == 0) return null; // nothing to do: no run record noise

        return await RunAsync(CatalogSyncKind.Enrichment, provider, async (run, consecutive, ct) =>
        {
            foreach (var candidate in candidates)
            {
                ct.ThrowIfCancellationRequested();
                var outcome = await AttemptAsync(run, consecutive, $"details {candidate.ExternalId}", async () =>
                {
                    var details = await provider.GetDetailsAsync(candidate.ExternalId, ct);
                    if (details is null)
                    {
                        await WithScopeAsync(s => s.GetRequiredService<CatalogBatchWriter>().MarkDetailsUnavailableAsync(candidate.Id, name, ct));
                        return new CatalogBatchCounts(0, 0, 1);
                    }
                    return await WriteAsync(name, [details], ct);
                }, ct);
                if (outcome is not null) run.RecordBatch(outcome.Inserted, outcome.Updated, outcome.Skipped);
                else if (consecutive.Exceeded) return;
            }
        }, cancellationToken);
    }

    /// <summary>UTC ticks until which on-demand enrichment is skipped because the provider just failed (circuit open).</summary>
    private long _immediateEnrichmentPausedUntil;

    public async Task<bool> TryEnrichNowAsync(Guid mediaId, CancellationToken cancellationToken)
    {
        if (!await WithScopeAsync(s => s.GetRequiredService<ICatalogEnrichmentRequests>().RequestAsync(mediaId, cancellationToken)))
            return false;
        if (_provider is not { } provider) return false;
        // Provider recently failed: serve stored data now (the title is flagged, background enrichment completes it).
        if (UtcNow.Ticks < Interlocked.Read(ref _immediateEnrichmentPausedUntil)) return false;

        var name = provider.Name;
        var externalId = await WithDbAsync(db => db.Media
            .Where(m => m.Id == mediaId)
            .SelectMany(m => m.ExternalIds)
            .Where(e => e.Provider == name)
            .Select(e => e.ExternalId)
            .FirstOrDefaultAsync(cancellationToken));
        if (externalId is null) return false;

        // One fetch per title at a time, across requests and instances.
        await using var lease = await distributedLock.TryAcquireAsync($"catalog-media:{mediaId}", cancellationToken);
        if (lease is null) return false;

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(_options.ImmediateEnrichmentTimeout);
        try
        {
            var details = await provider.GetDetailsAsync(externalId, budget.Token);
            if (details is null)
            {
                await WithScopeAsync(s => s.GetRequiredService<CatalogBatchWriter>().MarkDetailsUnavailableAsync(mediaId, name, cancellationToken));
                return false;
            }
            await WriteAsync(name, [details], cancellationToken);
            return true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Timeout or provider failure: the stored data is served; background enrichment picks the flag up.
            Interlocked.Exchange(ref _immediateEnrichmentPausedUntil, (UtcNow + _options.ImmediateEnrichmentCooldown).Ticks);
            logger.LogWarning("Immediate enrichment of {MediaId} via {Provider} deferred: {ErrorType} {Error}; on-demand fetches paused for {Cooldown}",
                mediaId, name, ex.GetType().Name, ex.Message, _options.ImmediateEnrichmentCooldown);
            return false;
        }
    }

    private sealed class FailureStreak(int limit)
    {
        private int _count;
        public bool Exceeded => _count >= limit;
        public void Reset() => _count = 0;
        public void Add() => _count++;
    }

    private async Task<CatalogSyncResult> RunAsync(
        CatalogSyncKind kind,
        IMovieMetadataProvider provider,
        Func<CatalogSyncRun, FailureStreak, CancellationToken, Task> body,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var run = CatalogSyncRun.Start(kind, provider.Name, UtcNow);
        await SaveRunAsync(run, closeInterrupted: true, cancellationToken);
        logger.LogInformation("Catalog {Kind} started for {Provider}", kind, provider.Name);

        var cancelled = false;
        var streak = new FailureStreak(_options.MaxConsecutiveFailures);
        try
        {
            await body(run, streak, cancellationToken);
            if (streak.Exceeded)
                logger.LogWarning("Catalog {Kind} for {Provider} stopped after {Failures} consecutive failures", kind, provider.Name, _options.MaxConsecutiveFailures);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            cancelled = true;
        }
        catch (CatalogProviderException ex) when (ex.IsFatal)
        {
            run.RecordFailure(ex.Message);
            signals?.Record(OperationalSignal.ProviderFailure);
            logger.LogError("Catalog {Kind} for {Provider} aborted: {Reason}", kind, provider.Name, ex.Message);
        }

        run.Complete(UtcNow, cancelled);
        await SaveRunAsync(run, closeInterrupted: false, CancellationToken.None);

        var result = new CatalogSyncResult(kind, provider.Name, run.Status, run.PagesProcessed, run.Inserted, run.Updated, run.Skipped, run.Failures, stopwatch.Elapsed);
        logger.LogInformation(
            "Catalog {Kind} {Status} for {Provider}: {Pages} batches, {Inserted} inserted, {Updated} updated, {Skipped} skipped, {Failures} failures in {DurationMs} ms",
            kind, result.Status, provider.Name, result.PagesProcessed, result.Inserted, result.Updated, result.Skipped, result.Failures, (long)result.Duration.TotalMilliseconds);
        return result;
    }

    /// <summary>Runs one unit of work; non-fatal failures are recorded and the run continues with the next unit.</summary>
    /// <remarks>
    /// Only our own cancellation stops the run. An HttpClient timeout is also an <see cref="OperationCanceledException"/>
    /// (TaskCanceledException) but means "provider did not answer": a unit failure like any other.
    /// </remarks>
    private async Task<T?> AttemptAsync<T>(CatalogSyncRun run, FailureStreak streak, string unit, Func<Task<T>> work, CancellationToken cancellationToken) where T : class
    {
        try
        {
            var result = await work();
            streak.Reset();
            return result;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is not CatalogProviderException { IsFatal: true })
        {
            streak.Add();
            run.RecordFailure($"{unit}: {ex.GetType().Name}: {ex.Message}");
            signals?.Record(OperationalSignal.ProviderFailure);
            logger.LogWarning("Catalog sync unit {Unit} failed: {ErrorType} {Error}", unit, ex.GetType().Name, ex.Message);
            return null;
        }
    }

    private Task<CatalogBatchCounts> WriteAsync(string provider, IReadOnlyList<ProviderMedia> items, CancellationToken ct) =>
        WithScopeAsync(s => s.GetRequiredService<CatalogBatchWriter>().WriteAsync(provider, items, ct));

    private async Task SaveRunAsync(CatalogSyncRun run, bool closeInterrupted, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        if (closeInterrupted)
        {
            // A process that died mid-run leaves "Running" rows behind; we hold the lock now, so they are over.
            var stale = await db.CatalogSyncRuns
                .Where(r => r.Kind == run.Kind && r.Provider == run.Provider && r.Status == CatalogSyncStatus.Running)
                .ToListAsync(cancellationToken);
            foreach (var interrupted in stale)
            {
                interrupted.RecordFailure("Interrupted before completion.");
                interrupted.Complete(UtcNow);
            }
            db.CatalogSyncRuns.Add(run);
        }
        else
        {
            db.CatalogSyncRuns.Update(run);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    private async Task WithScopeAsync(Func<IServiceProvider, Task> work)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        await work(scope.ServiceProvider);
    }

    private Task<T> WithDbAsync<T>(Func<IAppDbContext, Task<T>> query) =>
        WithScopeAsync(s => query(s.GetRequiredService<IAppDbContext>()));
}
