using CineMatch.Domain.Common;

namespace CineMatch.Domain.Users;

public sealed class User : Entity, IAuditable
{
    private User() { }

    /// <summary>Stored lower-cased; unique.</summary>
    public string Email { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;

    /// <summary><see cref="Common.SearchText"/> of the display name: people search never looks at the e-mail.</summary>
    public string SearchText { get; private set; } = "";
    public string PasswordHash { get; private set; } = null!;
    public DateTime? LastLoginAtUtc { get; private set; }

    /// <summary>Set once the taste onboarding has been submitted (or skipped); never cleared.</summary>
    public DateTime? OnboardingCompletedAtUtc { get; private set; }

    /// <summary>When the member last opened their notifications; anything newer counts as unread.</summary>
    public DateTime? NotificationsSeenAtUtc { get; private set; }

    /// <summary>May open the moderation queue. Granted by whoever runs the service (<c>ops/moderator.sh</c>), never through the API.</summary>
    public bool IsModerator { get; private set; }

    /// <summary>Set when a moderator suspended the account: it cannot sign in and nothing it shared is shown.</summary>
    public DateTime? SuspendedAtUtc { get; private set; }

    public bool HasCompletedOnboarding => OnboardingCompletedAtUtc is not null;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public static User Create(string email, string displayName, string passwordHash) =>
        new()
        {
            Email = NormalizeEmail(email),
            DisplayName = displayName.Trim(),
            SearchText = Common.SearchText.Normalize(displayName),
            PasswordHash = passwordHash,
        };

    public void RecordLogin(DateTime nowUtc) => LastLoginAtUtc = nowUtc;

    /// <summary>Idempotent: the first completion timestamp is kept.</summary>
    public void CompleteOnboarding(DateTime nowUtc) => OnboardingCompletedAtUtc ??= nowUtc;

    /// <summary>Never moves backwards (two devices marking at once keep the later time).</summary>
    public void MarkNotificationsSeen(DateTime nowUtc)
    {
        if (NotificationsSeenAtUtc is null || nowUtc > NotificationsSeenAtUtc) NotificationsSeenAtUtc = nowUtc;
    }

    public void Suspend(DateTime nowUtc)
    {
        if (IsModerator) throw new DomainException("A moderator cannot be suspended.");
        SuspendedAtUtc ??= nowUtc;
    }

    public void Reinstate() => SuspendedAtUtc = null;

    public void ChangePasswordHash(string passwordHash) => PasswordHash = passwordHash;

    public void ChangeDisplayName(string displayName)
    {
        DisplayName = displayName.Trim();
        SearchText = Common.SearchText.Normalize(displayName);
    }
}
