using System.Collections.Concurrent;

namespace CineMatch.Application.Seo;

/// <summary>Remembers generated documents (sitemaps) for a while so crawlers do not turn into database load.</summary>
public sealed class SeoDocumentCache(TimeProvider timeProvider)
{
    private readonly ConcurrentDictionary<string, (DateTime ExpiresUtc, string Value)> _entries = new();

    /// <summary>A zero lifetime disables caching. Null results (a page that does not exist) are never kept.</summary>
    public async Task<string?> GetOrCreateAsync(string key, TimeSpan lifetime, Func<Task<string?>> create)
    {
        if (lifetime <= TimeSpan.Zero) return await create();

        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (_entries.TryGetValue(key, out var hit) && hit.ExpiresUtc > now) return hit.Value;

        var value = await create();
        if (value is not null) _entries[key] = (now + lifetime, value);
        return value;
    }
}
