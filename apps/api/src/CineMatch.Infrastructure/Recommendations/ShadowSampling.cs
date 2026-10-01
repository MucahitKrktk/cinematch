using System.Text;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>
/// Deterministic user-based sampling for shadow: a user is in or out of the sample by <c>hash(salt, user id)</c> against the rate, so the
/// same user stays in (or out) request after request, across processes and restarts, and raising the rate only ever ADDS users (cohorts
/// are nested). Changing the salt draws a different cohort. No state, no randomness, nothing to persist.
/// </summary>
public static class ShadowSampling
{
    public static bool IsSampled(Guid userId, double rate, string salt) => rate >= 1 || (rate > 0 && Bucket(userId, salt) < rate);

    /// <summary>The user's position in [0, 1): sampled while rate &gt; bucket.</summary>
    public static double Bucket(Guid userId, string salt)
    {
        // FNV-1a over salt + user id bytes, finished with a mixing step so nearby ids do not land in nearby buckets.
        var hash = 14695981039346656037UL;
        foreach (var b in Encoding.UTF8.GetBytes(salt)) hash = (hash ^ b) * 1099511628211UL;
        foreach (var b in userId.ToByteArray()) hash = (hash ^ b) * 1099511628211UL;
        hash ^= hash >> 33;
        hash *= 0xff51afd7ed558ccdUL;
        hash ^= hash >> 33;
        return (hash >> 11) / (double)(1UL << 53);
    }
}
