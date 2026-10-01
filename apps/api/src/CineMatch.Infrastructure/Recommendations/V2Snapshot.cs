using CineMatch.Application.Recommendations.V2;
using Microsoft.Extensions.Logging;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>
/// An immutable, fully built view of the catalog for V2: the item index (features, statistics, priors, per-source lists) behind a
/// ready-to-use pipeline. Readers only ever see a complete snapshot; replacing it never mutates one in use.
/// </summary>
public sealed class V2CatalogSnapshot(RecommenderV2 pipeline, string version, DateTime builtAtUtc, TimeSpan buildDuration)
{
    public RecommenderV2 Pipeline { get; } = pipeline;
    public string Version { get; } = version;
    public DateTime BuiltAtUtc { get; } = builtAtUtc;
    public TimeSpan BuildDuration { get; } = buildDuration;
    public int TitleCount => Pipeline.Index.Titles.Count;
}

/// <summary>What a request may ask the snapshot lifecycle for: the current snapshot (or none yet) and a version check.</summary>
public interface IV2SnapshotProvider
{
    /// <summary>The last good snapshot, or null before the first successful build (or when shadow is off).</summary>
    V2CatalogSnapshot? Current { get; }

    /// <summary>Asks for a version check soon (e.g. after a catalog sync); returns immediately, rebuilds only if the catalog changed.</summary>
    void RequestRefresh();
}

public enum SnapshotRefreshOutcome
{
    Unchanged,
    Rebuilt,
    Failed,
}

/// <summary>
/// The snapshot lifecycle without hosting concerns: single-flight refresh, atomic replacement, last-good on failure.
/// <list type="bullet">
/// <item>One refresh at a time; a second caller waits and then finds the version already current.</item>
/// <item>The new snapshot is built completely off to the side and swapped in with one reference exchange: concurrent readers see the old or the new one, never a partial one.</item>
/// <item>A failed probe or build changes nothing: the last good snapshot keeps serving; the failure is counted and logged by type only.</item>
/// <item>Cancellation (shutdown) propagates without touching the current snapshot.</item>
/// </list>
/// </summary>
public sealed class V2SnapshotManager(
    Func<CancellationToken, Task<string>> probeVersion,
    Func<CancellationToken, Task<RecommenderV2>> build,
    TimeProvider timeProvider,
    ILogger logger)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private V2CatalogSnapshot? _current;
    private int _consecutiveFailures;
    private long _rebuilds, _failures;

    public V2CatalogSnapshot? Current => Volatile.Read(ref _current);
    public int ConsecutiveFailures => Volatile.Read(ref _consecutiveFailures);
    public long Rebuilds => Interlocked.Read(ref _rebuilds);
    public long Failures => Interlocked.Read(ref _failures);
    public DateTime? LastFailureUtc { get; private set; }

    /// <summary>Releases the snapshot (shadow switched off): its memory becomes collectable once the last reader is done.</summary>
    public void Clear() => Interlocked.Exchange(ref _current, null);

    public async Task<SnapshotRefreshOutcome> RefreshAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var version = await probeVersion(cancellationToken);
            if (Current is { } existing && existing.Version == version) return SnapshotRefreshOutcome.Unchanged;

            var started = timeProvider.GetTimestamp();
            var pipeline = await build(cancellationToken);
            var next = new V2CatalogSnapshot(pipeline, version, timeProvider.GetUtcNow().UtcDateTime, timeProvider.GetElapsedTime(started));

            Interlocked.Exchange(ref _current, next); // atomic replacement; the old snapshot is collected once its last reader is done
            Interlocked.Exchange(ref _consecutiveFailures, 0);
            Interlocked.Increment(ref _rebuilds);
            logger.LogInformation("V2 catalog snapshot rebuilt: {Titles} titles in {ElapsedMs:F0} ms", next.TitleCount, next.BuildDuration.TotalMilliseconds);
            return SnapshotRefreshOutcome.Rebuilt;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _consecutiveFailures);
            Interlocked.Increment(ref _failures);
            LastFailureUtc = timeProvider.GetUtcNow().UtcDateTime;
            // Type only: exception messages can carry connection strings or data.
            logger.LogWarning("V2 catalog snapshot refresh failed ({ExceptionType}); the last good snapshot stays in use", ex.GetType().Name);
            return SnapshotRefreshOutcome.Failed;
        }
        finally
        {
            _gate.Release();
        }
    }
}
