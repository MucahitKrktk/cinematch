using CineMatch.Domain.Common;

namespace CineMatch.Domain.Users;

/// <summary>
/// One-time password reset grant. Only a hash of the token value is persisted (the value itself travels by e-mail),
/// it expires, and it can be consumed exactly once (row-versioned, so two concurrent resets cannot both win).
/// </summary>
public sealed class PasswordResetToken : Entity
{
    private PasswordResetToken() { }

    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? UsedAtUtc { get; private set; }

    public static PasswordResetToken Issue(Guid userId, string tokenHash, DateTime nowUtc, TimeSpan lifetime) =>
        new() { UserId = userId, TokenHash = tokenHash, CreatedAtUtc = nowUtc, ExpiresAtUtc = nowUtc.Add(lifetime) };

    public bool IsUsable(DateTime nowUtc) => UsedAtUtc is null && nowUtc < ExpiresAtUtc;

    /// <summary>Consumed by a reset, or retired because a newer link replaced it.</summary>
    public void MarkUsed(DateTime nowUtc) => UsedAtUtc ??= nowUtc;
}
