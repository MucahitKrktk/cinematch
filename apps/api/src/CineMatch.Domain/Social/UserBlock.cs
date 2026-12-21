using CineMatch.Domain.Common;

namespace CineMatch.Domain.Social;

/// <summary>One member blocking another. At most one row per pair. The effect is mutual: neither sees the other's content.</summary>
public sealed class UserBlock
{
    private UserBlock() { }

    public Guid BlockerId { get; private set; }
    public Guid BlockedId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static UserBlock Create(Guid blockerId, Guid blockedId, DateTime nowUtc)
    {
        if (blockerId == blockedId) throw new DomainException("You cannot block yourself.");
        return new UserBlock { BlockerId = blockerId, BlockedId = blockedId, CreatedAtUtc = nowUtc };
    }
}
