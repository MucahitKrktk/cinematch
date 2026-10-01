using CineMatch.Domain.Common;

namespace CineMatch.Domain.Social;

/// <summary>One user following another. At most one row per pair; nobody follows themselves.</summary>
public sealed class UserFollow
{
    private UserFollow() { }

    public Guid FollowerId { get; private set; }
    public Guid FolloweeId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static UserFollow Create(Guid followerId, Guid followeeId, DateTime nowUtc)
    {
        if (followerId == followeeId) throw new DomainException("You cannot follow yourself.");
        return new UserFollow { FollowerId = followerId, FolloweeId = followeeId, CreatedAtUtc = nowUtc };
    }
}
