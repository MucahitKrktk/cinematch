namespace CineMatch.Api.Infrastructure;

public sealed class AuthRateLimitOptions
{
    public const string SectionName = "RateLimiting";
    public const string CredentialsPolicy = "auth-credentials";
    public const string RefreshPolicy = "auth-refresh";
    public const string DecisionPolicy = "decision";

    /// <summary>Login/register attempts per IP per minute.</summary>
    public int CredentialsPermitLimit { get; set; } = 10;

    /// <summary>Refresh/logout calls per IP per minute (session restore, several tabs).</summary>
    public int RefreshPermitLimit { get; set; } = 60;

    /// <summary>
    /// "Bu akşam" decisions per user (or IP for guests) per minute. The decision is the most expensive uncached call;
    /// the UI needs at most four per set of choices, so this only stops scripted hammering.
    /// </summary>
    public int DecisionPermitLimit { get; set; } = 60;
}
