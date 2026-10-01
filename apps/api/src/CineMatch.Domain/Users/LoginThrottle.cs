namespace CineMatch.Domain.Users;

/// <summary>
/// Failed sign-in attempts for one account key: a hash of the normalized email, kept for existing and unknown
/// emails alike so the throttle never reveals which addresses have accounts. Written atomically by the
/// login throttle store; an expired window starts over at the next failure.
/// </summary>
public sealed class LoginThrottle
{
    private LoginThrottle() { }

    public string KeyHash { get; private set; } = null!;
    public int Failures { get; private set; }
    public DateTime WindowStartedAtUtc { get; private set; }

    public bool IsLocked(DateTime nowUtc, int maxFailures, TimeSpan window) =>
        Failures >= maxFailures && nowUtc < WindowStartedAtUtc + window;
}
