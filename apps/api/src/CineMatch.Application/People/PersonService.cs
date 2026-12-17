using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Application.Common.Exceptions;
using CineMatch.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CineMatch.Application.People;

/// <param name="Roles">What the person does in the titles the catalog holds (Cast, Director, Writer, Creator), most frequent first.</param>
/// <param name="TitleCount">Catalog titles the person is credited on; the list itself is the catalog filtered by person.</param>
/// <param name="BiographyLanguage">"tr" or the fallback language, so clients can mark a biography that is not in Turkish.</param>
/// <param name="ProfileComplete">False when the biography source could not be reached: the page still shows name, photo and titles.</param>
public sealed record PersonDto(
    Guid Id,
    string Name,
    string? ProfileUrl,
    IReadOnlyList<CreditRole> Roles,
    int TitleCount,
    string? KnownFor,
    string? Biography,
    string? BiographyLanguage,
    DateOnly? Birthday,
    DateOnly? Deathday,
    string? PlaceOfBirth,
    bool ProfileComplete);

public interface IPersonService
{
    Task<PersonDto> GetAsync(Guid personId, CancellationToken cancellationToken);
}

public sealed class PersonService(
    IAppDbContext db,
    IEnumerable<IPersonProvider> providers,
    IArtworkUrlResolver artwork,
    ILogger<PersonService> logger,
    IOperationalSignals? signals = null) : IPersonService
{
    public async Task<PersonDto> GetAsync(Guid personId, CancellationToken cancellationToken)
    {
        var person = await db.People
            .AsNoTracking()
            .Where(p => p.Id == personId)
            .Select(p => new { p.Id, p.Name, p.ProfileImageUrl, p.ExternalProvider, p.ExternalId })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Person", personId);

        // Adult titles are never shown anywhere, so they do not count here either.
        var credits = await db.Media
            .Where(m => !m.IsAdult)
            .SelectMany(m => m.Credits.Where(c => c.PersonId == personId).Select(c => new { MediaId = m.Id, c.Role }))
            .ToListAsync(cancellationToken);
        var roles = credits.GroupBy(c => c.Role).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).ToList();
        var titleCount = credits.Select(c => c.MediaId).Distinct().Count();

        PersonProfile? profile = null;
        var complete = true;
        var provider = providers.FirstOrDefault(p => p.ProviderName == person.ExternalProvider);
        if (provider is not null)
        {
            try
            {
                profile = await provider.GetProfileAsync(person.ExternalId, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                complete = false;
                signals?.Record(OperationalSignal.ProviderFailure);
                logger.LogWarning("Person profile for {PersonId} failed: {ErrorType}", personId, ex.GetType().Name);
            }
        }

        return new PersonDto(
            person.Id, person.Name, artwork.Profile(person.ProfileImageUrl, ArtworkSize.Large), roles, titleCount,
            profile?.KnownFor, profile?.Biography, profile?.BiographyLanguage, profile?.Birthday, profile?.Deathday, profile?.PlaceOfBirth, complete);
    }
}
