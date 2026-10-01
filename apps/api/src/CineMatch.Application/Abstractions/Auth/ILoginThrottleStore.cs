namespace CineMatch.Application.Abstractions.Auth;

/// <summary>
/// Failed sign-in counters (<see cref="Domain.Users.LoginThrottle"/>). Each write is one atomic statement, so
/// parallel attempts against one account (a botnet) are all counted without conflicts or retries.
/// </summary>
public interface ILoginThrottleStore
{
    /// <summary>Counts one failure for <paramref name="keyHash"/>; a window older than <paramref name="window"/> starts over.</summary>
    Task RecordFailureAsync(string keyHash, DateTime nowUtc, TimeSpan window, CancellationToken cancellationToken);

    Task ClearAsync(string keyHash, CancellationToken cancellationToken);

    /// <summary>Removes up to <paramref name="max"/> counters whose window has ended (they neither lock nor count).</summary>
    Task PurgeExpiredAsync(DateTime nowUtc, TimeSpan window, int max, CancellationToken cancellationToken);
}
