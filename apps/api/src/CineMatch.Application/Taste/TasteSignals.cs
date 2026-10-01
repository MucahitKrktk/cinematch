using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Recommendations;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Taste;

public sealed record GenreRef(string Slug, string Name);

/// <summary>One title the user has a state for, with the metadata taste features need and its signal weight.</summary>
public sealed record TasteInput(
    Guid MediaId,
    string Title,
    MediaType Type,
    int? Year,
    int? RuntimeMinutes,
    IReadOnlyList<GenreRef> Genres,
    double Weight,
    byte? Rating,
    decimal? CommunityRating,
    DateTime LastActivityUtc);

/// <summary>
/// The single read model behind both the recommendation engine's taste profile and the user-facing Film DNA:
/// current interaction state (not replayed events) + the media metadata, in two queries.
/// </summary>
public interface ITasteSignalReader
{
    Task<IReadOnlyList<TasteInput>> ReadAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class TasteSignalReader(IAppDbContext db) : ITasteSignalReader
{
    public async Task<IReadOnlyList<TasteInput>> ReadAsync(Guid userId, CancellationToken cancellationToken)
    {
        var states = await db.UserMediaInteractions.AsNoTracking().Where(i => i.UserId == userId).ToListAsync(cancellationToken);
        if (states.Count == 0) return [];

        var ids = states.Select(s => s.MediaId).ToList();
        var media = await db.Media
            .AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .Select(m => new
            {
                m.Id,
                m.Title,
                m.Type,
                m.ReleaseYear,
                m.RuntimeMinutes,
                Genres = m.Genres.OrderBy(g => g.Position).Select(g => new GenreRef(g.Genre.Slug, g.Genre.Name)).ToList(),
                Community = m.Ratings.Max(r => (decimal?)r.Value),
            })
            .ToDictionaryAsync(m => m.Id, cancellationToken);

        return states
            .Where(s => media.ContainsKey(s.MediaId))
            .Select(s =>
            {
                var m = media[s.MediaId];
                return new TasteInput(m.Id, m.Title, m.Type, m.ReleaseYear, m.RuntimeMinutes, m.Genres,
                    TasteProfile.WeightOf(s), s.Rating, m.Community, LastActivity(s));
            })
            .OrderBy(i => i.MediaId) // deterministic input order
            .ToList();
    }

    private static DateTime LastActivity(UserMediaInteraction s) =>
        new[] { s.FavoritedAtUtc, s.ReactedAtUtc, s.RatedAtUtc, s.WatchedAtUtc, s.WatchlistedAtUtc }.Max() ?? s.UpdatedAtUtc;
}
