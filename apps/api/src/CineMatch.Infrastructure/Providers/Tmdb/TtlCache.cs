namespace CineMatch.Infrastructure.Providers.Tmdb;

/// <summary>
/// Small in-memory cache with per-outcome lifetimes and single-flight loading: concurrent callers for one key share one load.
/// A load runs to completion even if the first caller gives up (each caller only stops waiting). Bounded: when full it drops
/// expired entries, and if that is not enough, everything.
/// </summary>
internal sealed class TtlCache<T>(TimeProvider clock, int capacity)
{
    private sealed class Entry
    {
        public Task<T> Load { get; set; } = null!;
        /// <summary>In flight = never expires; set when the load completes.</summary>
        public DateTime ExpiresAtUtc { get; set; } = DateTime.MaxValue;
    }

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public int Count
    {
        get { lock (_gate) return _entries.Count; }
    }

    public Task<T> GetAsync(string key, Func<Task<T>> load, TimeSpan successTtl, TimeSpan failureTtl, CancellationToken cancellationToken)
    {
        Entry entry;
        lock (_gate)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            if (!_entries.TryGetValue(key, out entry!) || entry.ExpiresAtUtc <= now)
            {
                if (_entries.Count >= capacity) MakeRoom(now);
                entry = new Entry();
                _entries[key] = entry;
                var created = entry;
                created.Load = Task.Run(async () =>
                {
                    try
                    {
                        var value = await load();
                        Expire(created, successTtl);
                        return value;
                    }
                    catch
                    {
                        Expire(created, failureTtl);
                        throw;
                    }
                });
            }
        }
        return entry.Load.WaitAsync(cancellationToken);
    }

    private void Expire(Entry entry, TimeSpan ttl)
    {
        lock (_gate) entry.ExpiresAtUtc = clock.GetUtcNow().UtcDateTime + ttl;
    }

    private void MakeRoom(DateTime now)
    {
        foreach (var key in _entries.Where(e => e.Value.ExpiresAtUtc <= now).Select(e => e.Key).ToList()) _entries.Remove(key);
        if (_entries.Count >= capacity) _entries.Clear();
    }
}
