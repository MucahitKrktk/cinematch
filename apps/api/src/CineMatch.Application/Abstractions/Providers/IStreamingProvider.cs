namespace CineMatch.Application.Abstractions.Providers;

/// <summary>"Where to watch" availability per country.</summary>
public interface IStreamingProvider
{
    /// <summary>
    /// What the source says is available for the title in <paramref name="countryCode"/>. An empty offer list means the source
    /// answered and has nothing; a failure (network, quota, credentials) throws, so callers can tell "none" from "unknown".
    /// </summary>
    Task<StreamingAvailability> GetAvailabilityAsync(
        IReadOnlyCollection<ExternalMediaRef> references, string countryCode, CancellationToken cancellationToken);
}
