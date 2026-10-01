using CineMatch.Application.Abstractions.Auth;
using CineMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Infrastructure.Auth;

internal sealed class LoginThrottleStore(AppDbContext db) : ILoginThrottleStore
{
    public Task RecordFailureAsync(string keyHash, DateTime nowUtc, TimeSpan window, CancellationToken cancellationToken)
    {
        var expiredBefore = nowUtc - window;
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO login_throttles (key_hash, failures, window_started_at_utc) VALUES ({keyHash}, 1, {nowUtc})
            ON CONFLICT (key_hash) DO UPDATE SET
                failures = CASE WHEN login_throttles.window_started_at_utc <= {expiredBefore} THEN 1 ELSE login_throttles.failures + 1 END,
                window_started_at_utc = CASE WHEN login_throttles.window_started_at_utc <= {expiredBefore} THEN {nowUtc} ELSE login_throttles.window_started_at_utc END
            """, cancellationToken);
    }

    public Task ClearAsync(string keyHash, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM login_throttles WHERE key_hash = {keyHash}", cancellationToken);

    public Task PurgeExpiredAsync(DateTime nowUtc, TimeSpan window, int max, CancellationToken cancellationToken)
    {
        var expiredBefore = nowUtc - window;
        // The outer condition is re-checked on rows a concurrent attempt just restarted, which are then kept.
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM login_throttles
            WHERE window_started_at_utc <= {expiredBefore}
              AND key_hash IN (SELECT key_hash FROM login_throttles WHERE window_started_at_utc <= {expiredBefore}
                               ORDER BY window_started_at_utc LIMIT {max})
            """, cancellationToken);
    }
}
