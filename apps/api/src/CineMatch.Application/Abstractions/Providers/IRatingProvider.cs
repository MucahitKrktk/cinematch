namespace CineMatch.Application.Abstractions.Providers;

/// <summary>Supplementary aggregate ratings (IMDb, Rotten Tomatoes, ...), resolved via cross-referenced ids.</summary>
public interface IRatingProvider
{
    string Source { get; }

    Task<ProviderRating?> GetRatingAsync(IReadOnlyCollection<ExternalMediaRef> references, CancellationToken cancellationToken);
}
