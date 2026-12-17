using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Application.Common.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CineMatch.Application.Details;

public enum TrailerStatus
{
    /// <summary>No trailer source is integrated.</summary>
    NotConfigured = 0,
    Available = 1,
    /// <summary>The source answered and has no trailer for the title.</summary>
    None = 2,
    /// <summary>The source could not be reached; unknown, not "none".</summary>
    Unavailable = 3,
}

/// <param name="YouTubeKey">The video id; clients build the embed/watch URL themselves (nothing else is accepted from the source).</param>
public sealed record TrailerDto(TrailerStatus Status, string? YouTubeKey = null, string? Name = null, string? Language = null);

public interface ITrailerService
{
    Task<TrailerDto> GetAsync(Guid mediaId, CancellationToken cancellationToken);
}

public sealed class TrailerService(
    IAppDbContext db,
    IEnumerable<ITrailerProvider> providers,
    ILogger<TrailerService> logger,
    IOperationalSignals? signals = null) : ITrailerService
{
    public async Task<TrailerDto> GetAsync(Guid mediaId, CancellationToken cancellationToken)
    {
        var references = await db.Media
            .Where(m => m.Id == mediaId && !m.IsAdult)
            .Select(m => m.ExternalIds.Select(e => new { e.Provider, e.ExternalId }).ToList())
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Media", mediaId);

        var provider = providers.FirstOrDefault();
        if (provider is null) return new TrailerDto(TrailerStatus.NotConfigured);

        try
        {
            var trailer = await provider.GetTrailerAsync(references.Select(r => new ExternalMediaRef(r.Provider, r.ExternalId)).ToList(), cancellationToken);
            return trailer is null
                ? new TrailerDto(TrailerStatus.None)
                : new TrailerDto(TrailerStatus.Available, trailer.YouTubeKey, trailer.Name, trailer.Language);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            signals?.Record(OperationalSignal.ProviderFailure);
            logger.LogWarning("Trailer lookup for {MediaId} failed: {ErrorType}", mediaId, ex.GetType().Name);
            return new TrailerDto(TrailerStatus.Unavailable);
        }
    }
}
