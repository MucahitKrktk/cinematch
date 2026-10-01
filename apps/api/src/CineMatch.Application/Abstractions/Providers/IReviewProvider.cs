namespace CineMatch.Application.Abstractions.Providers;

/// <summary>Critic or community reviews from external sources (distinct from in-app user reviews).</summary>
public interface IReviewProvider
{
    Task<IReadOnlyList<ExternalReview>> GetReviewsAsync(
        IReadOnlyCollection<ExternalMediaRef> references, int limit, CancellationToken cancellationToken);
}
