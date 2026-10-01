namespace CineMatch.Application.Account;

/// <summary>Bound from the "Account" configuration section by Infrastructure.</summary>
public sealed class AccountOptions
{
    public const string SectionName = "Account";

    /// <summary>Public address of the web app; reset links point at <c>{PublicWebUrl}/reset-password</c>.</summary>
    public string PublicWebUrl { get; set; } = "http://localhost:5173";

    public TimeSpan PasswordResetLifetime { get; set; } = TimeSpan.FromMinutes(60);

    /// <summary>A new reset mail for the same account is not sent sooner than this (mail-bombing protection).</summary>
    public TimeSpan PasswordResetCooldown { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>Most recent recommendation impressions included in a data export.</summary>
    public int ExportMaxImpressions { get; set; } = 2000;
}
