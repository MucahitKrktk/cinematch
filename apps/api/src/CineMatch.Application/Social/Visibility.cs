using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Domain.Reviews;
using CineMatch.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Social;

/// <summary>
/// The one definition of who may see whom. A suspended member is visible to nobody else, and a block hides both members
/// from each other. Every read that shows one member's content to another goes through here.
/// </summary>
internal static class Visibility
{
    /// <summary>Members the viewer may see (a guest is a null viewer). Always includes the viewer.</summary>
    public static IQueryable<User> VisibleUsers(this IAppDbContext db, Guid? viewerId) =>
        db.Users.AsNoTracking().Where(u => u.Id == viewerId
            || (u.SuspendedAtUtc == null
                && !db.UserBlocks.Any(b => (b.BlockerId == viewerId && b.BlockedId == u.Id) || (b.BlockerId == u.Id && b.BlockedId == viewerId))));

    /// <summary>Reviews the viewer may see: by visible members and not removed by a moderator. Always includes the viewer's own.</summary>
    public static IQueryable<Review> VisibleReviews(this IAppDbContext db, Guid? viewerId)
    {
        var authors = db.VisibleUsers(viewerId);
        return db.Reviews.AsNoTracking().Where(r => r.UserId == viewerId || (r.HiddenAtUtc == null && authors.Any(u => u.Id == r.UserId)));
    }
}
