namespace CineMatch.Application.Abstractions;

/// <summary>Cross-process mutual exclusion (several API instances may run background workers).</summary>
public interface IDistributedLock
{
    /// <summary>Returns a lease to dispose, or null when another holder already owns <paramref name="name"/>.</summary>
    Task<IAsyncDisposable?> TryAcquireAsync(string name, CancellationToken cancellationToken);
}
