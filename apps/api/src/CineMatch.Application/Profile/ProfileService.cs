using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Catalog;
using CineMatch.Application.Common.Exceptions;
using CineMatch.Application.Library;
using CineMatch.Application.Taste;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Profile;

public interface IProfileService
{
    Task<ProfileDto> GetAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>Personal profile + Film DNA, computed on request from the shared taste read model (a few bounded queries).</summary>
public sealed class ProfileService(
    IAppDbContext db,
    ITasteSignalReader signals,
    ILibraryService library,
    IArtworkUrlResolver artwork) : IProfileService
{
    public async Task<ProfileDto> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.Id, u.DisplayName, u.CreatedAtUtc })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("User", userId);

        var dna = FilmDna.Calculate(await signals.ReadAsync(userId, cancellationToken));
        var ids = dna.Representative.ToList();
        var rows = ids.Count == 0
            ? []
            : await db.Media.AsNoTracking().Where(m => ids.Contains(m.Id)).SelectSummaryRows().ToDictionaryAsync(r => r.Id, cancellationToken);

        var taste = new TasteProfileDto(
            dna.Stage, dna.SignalCount, dna.PositiveCount, dna.TopGenres, dna.LessPreferred, dna.Eras, dna.Runtimes, dna.Types, dna.Ratings,
            ids.Where(rows.ContainsKey).Select(id => rows[id].ToDto(artwork)).ToList());

        return new ProfileDto(user.Id, user.DisplayName, user.CreatedAtUtc, await library.CountsAsync(userId, cancellationToken), taste);
    }
}
