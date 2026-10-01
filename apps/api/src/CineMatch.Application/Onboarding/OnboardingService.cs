using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Auth;
using CineMatch.Application.Catalog;
using CineMatch.Application.Common.Exceptions;
using CineMatch.Application.Interactions;
using CineMatch.Domain.Interactions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CineMatch.Application.Onboarding;

public interface IOnboardingService
{
    /// <summary>Well-known titles with posters, used for the "what have you watched" grid.</summary>
    Task<IReadOnlyList<MediaSummaryDto>> GetCatalogAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Persists the initial taste signals and marks onboarding complete in one transaction.
    /// Idempotent: once completed, further submissions return the current state without changes.
    /// </summary>
    Task<UserDto> CompleteAsync(Guid userId, CompleteOnboardingRequest request, CancellationToken cancellationToken);
}

public sealed class OnboardingService(
    IAppDbContext db,
    TimeProvider timeProvider,
    IValidator<CompleteOnboardingRequest> validator,
    ILogger<OnboardingService> logger,
    IArtworkUrlResolver artwork) : IOnboardingService
{
    public const int CatalogSize = 36;

    public async Task<IReadOnlyList<MediaSummaryDto>> GetCatalogAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Media
            .AsNoTracking()
            .Where(m => m.PosterPath != null && !m.IsAdult)
            .OrderByDescending(m => m.Popularity)
            .Take(CatalogSize)
            .SelectSummaryRows()
            .ToListAsync(cancellationToken);
        return rows.Select(r => r.ToDto(artwork)).ToList();
    }

    public async Task<UserDto> CompleteAsync(Guid userId, CompleteOnboardingRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User", userId);
        if (user.HasCompletedOnboarding)
            return UserDto.From(user);

        var mediaIds = request.Selections.Select(s => s.MediaId).ToList();
        var knownIds = await db.Media
            .Where(m => mediaIds.Contains(m.Id))
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);
        var unknown = mediaIds.Except(knownIds).ToList();
        if (unknown.Count > 0)
            throw new ValidationException([new ValidationFailure(nameof(request.Selections), $"Unknown media: {string.Join(", ", unknown)}")]);

        var existing = await db.UserMediaInteractions
            .Where(i => i.UserId == userId && mediaIds.Contains(i.MediaId))
            .ToDictionaryAsync(i => i.MediaId, cancellationToken);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        foreach (var selection in request.Selections)
        {
            if (!existing.TryGetValue(selection.MediaId, out var interaction))
            {
                interaction = UserMediaInteraction.Start(userId, selection.MediaId);
                db.UserMediaInteractions.Add(interaction);
            }

            ApplySelection(interaction, selection.Preference, now);
            db.CollectEvents(interaction);
        }

        user.CompleteOnboarding(now);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "User {UserId} completed onboarding with {SelectionCount} titles", userId, request.Selections.Count);
        return UserDto.From(user);
    }

    private static void ApplySelection(UserMediaInteraction interaction, OnboardingPreference preference, DateTime now)
    {
        const InteractionSource source = InteractionSource.Onboarding;

        interaction.MarkWatched(source, now);
        switch (preference)
        {
            case OnboardingPreference.Like:
                interaction.React(Reaction.Like, source, now);
                break;
            case OnboardingPreference.Dislike:
                interaction.React(Reaction.Dislike, source, now);
                break;
            case OnboardingPreference.Favorite:
                interaction.SetFavorite(true, source, now);
                break;
        }
    }
}
