namespace CineMatch.Application.Abstractions.Providers;

/// <summary>The trailer of a title.</summary>
public interface ITrailerProvider
{
    /// <summary>The best trailer the source has, or null when it has none. A failure throws, so callers can tell "none" from "unknown".</summary>
    Task<MediaTrailer?> GetTrailerAsync(IReadOnlyCollection<ExternalMediaRef> references, CancellationToken cancellationToken);
}
