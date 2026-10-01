using CineMatch.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Account;

internal static class AccountSessions
{
    /// <summary>
    /// Ends the user's sessions, optionally keeping one (the caller's own). The tokens are deleted rather than revoked: a
    /// revoked token that is presented again is treated as theft and revokes the whole family, which would sign out the very
    /// session that just changed the password as soon as a stale device retried.
    /// </summary>
    public static async Task EndAsync(IAppDbContext db, Guid userId, Guid? exceptTokenId, CancellationToken cancellationToken) =>
        db.RefreshTokens.RemoveRange(await db.RefreshTokens
            .Where(t => t.UserId == userId && t.Id != exceptTokenId)
            .ToListAsync(cancellationToken));
}
