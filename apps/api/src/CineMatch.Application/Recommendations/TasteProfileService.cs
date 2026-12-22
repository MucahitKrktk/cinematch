using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Taste;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Recommendations;

public interface ITasteProfileService
{
    Task<TasteProfile> BuildAsync(Guid? userId, CancellationToken cancellationToken);
}

/// <summary>Engine view of the shared taste read model (<see cref="ITasteSignalReader"/>): genre names as keys.</summary>
public sealed class TasteProfileService(ITasteSignalReader reader, IAppDbContext db) : ITasteProfileService
{
    /// <summary>The strongest likes whose "people also liked" lists are read (20 entries each).</summary>
    private const int MaxLinkedLikes = 200;

    public async Task<TasteProfile> BuildAsync(Guid? userId, CancellationToken cancellationToken)
    {
        if (userId is not { } id) return TasteProfile.Empty;
        var taste = ToProfile(await reader.ReadAsync(id, cancellationToken));
        if (taste.Positive.Count == 0) return taste;

        var liked = taste.Positive.Take(MaxLinkedLikes).Select(p => p.MediaId).ToList();
        return taste.WithLinks(await db.MediaSimilars.AsNoTracking()
            .Where(s => liked.Contains(s.MediaId))
            .Select(s => new LikedLink(s.MediaId, s.SimilarId, s.Rank))
            .ToListAsync(cancellationToken));
    }

    public static TasteProfile ToProfile(IEnumerable<TasteInput> inputs) =>
        TasteProfile.From(inputs.Select(i => new TasteSignal(i.MediaId, i.Title, i.Genres.Select(g => g.Name).ToList(), i.Weight)));
}
