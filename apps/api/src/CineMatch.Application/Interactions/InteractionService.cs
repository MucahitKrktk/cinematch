using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Common.Exceptions;
using CineMatch.Domain.Interactions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Interactions;

public interface IInteractionService
{
    /// <summary>
    /// Applies one action for the user through the domain aggregate and persists state + events in one transaction.
    /// State actions are idempotent: repeating one emits no new event.
    /// </summary>
    Task<InteractionStateDto> ApplyAsync(Guid userId, InteractionRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Sets (1–10) or removes (<c>null</c>) the user's rating. Rating implies watched (domain rule); removing a rating keeps
    /// the title watched. Repeating the current rating changes nothing and emits no event.
    /// </summary>
    Task<InteractionStateDto> RateAsync(Guid userId, Guid mediaId, byte? rating, CancellationToken cancellationToken);
}

public sealed class InteractionService(
    IAppDbContext db,
    TimeProvider timeProvider,
    IValidator<InteractionRequest> validator) : IInteractionService
{
    /// <summary>
    /// Concurrent requests for the same user/title are retried on fresh state this many times in total. Every round at
    /// least one writer commits, so N simultaneous writers need up to N attempts: 3 let the 6th of six parallel requests
    /// (several tabs, rapid taps) fail with 409 about once in a dozen runs.
    /// </summary>
    public const int MaxAttempts = 8;

    public async Task<InteractionStateDto> ApplyAsync(Guid userId, InteractionRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        return await MutateAsync(userId, request.MediaId,
            (interaction, now) => Apply(interaction, request.Action, request.Source, now), cancellationToken);
    }

    public async Task<InteractionStateDto> RateAsync(Guid userId, Guid mediaId, byte? rating, CancellationToken cancellationToken)
    {
        if (rating is { } value && value is < UserMediaInteraction.MinRating or > UserMediaInteraction.MaxRating)
            throw new ValidationException([new FluentValidation.Results.ValidationFailure("rating", $"Rating must be between {UserMediaInteraction.MinRating} and {UserMediaInteraction.MaxRating}.")]);

        return await MutateAsync(userId, mediaId, (interaction, now) =>
        {
            if (rating is { } r)
            {
                if (interaction.Rating != r) interaction.Rate(r, InteractionSource.Detail, now);
            }
            else interaction.ClearRating(InteractionSource.Detail, now);
        }, cancellationToken);
    }

    private async Task<InteractionStateDto> MutateAsync(
        Guid userId, Guid mediaId, Action<UserMediaInteraction, DateTime> mutate, CancellationToken cancellationToken)
    {
        if (!await db.Media.AnyAsync(m => m.Id == mediaId, cancellationToken))
            throw new NotFoundException("Media", mediaId);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await ApplyOnceAsync(userId, mediaId, mutate, cancellationToken);
            }
            catch (DbUpdateException) when (attempt < MaxAttempts)
            {
                // Another request created or changed this state in between (row version / primary key conflict):
                // re-read and apply the action to the current state, so domain rules hold for the combined result.
                db.DiscardChanges();
            }
        }
    }

    private async Task<InteractionStateDto> ApplyOnceAsync(
        Guid userId, Guid mediaId, Action<UserMediaInteraction, DateTime> mutate, CancellationToken cancellationToken)
    {
        var existing = await db.UserMediaInteractions
            .FirstOrDefaultAsync(i => i.UserId == userId && i.MediaId == mediaId, cancellationToken);
        var interaction = existing ?? UserMediaInteraction.Start(userId, mediaId);

        mutate(interaction, timeProvider.GetUtcNow().UtcDateTime);

        // A skip (or a no-op on an unknown title) must not create an empty state row; its event is still logged.
        if (existing is null && interaction.HasState)
            db.UserMediaInteractions.Add(interaction);

        var changed = interaction.PendingEvents.Count > 0;
        db.CollectEvents(interaction);
        if (changed) await db.SaveChangesAsync(cancellationToken);

        return InteractionStateDto.From(interaction);
    }

    private static void Apply(UserMediaInteraction interaction, InteractionAction action, InteractionSource source, DateTime now)
    {
        switch (action)
        {
            case InteractionAction.Like: interaction.React(Reaction.Like, source, now); break;
            case InteractionAction.Dislike: interaction.React(Reaction.Dislike, source, now); break;
            case InteractionAction.ClearReaction: interaction.React(Reaction.None, source, now); break;
            case InteractionAction.Skip: interaction.Skip(source, now); break;
            case InteractionAction.WatchlistAdd: interaction.AddToWatchlist(source, now); break;
            case InteractionAction.WatchlistRemove: interaction.RemoveFromWatchlist(source, now); break;
            case InteractionAction.Watched: interaction.MarkWatched(source, now); break;
            case InteractionAction.Unwatched: interaction.MarkUnwatched(source, now); break;
            case InteractionAction.Favorite: interaction.SetFavorite(true, source, now); break;
            case InteractionAction.Unfavorite: interaction.SetFavorite(false, source, now); break;
            case InteractionAction.AcceptRecommendation: interaction.AcceptRecommendation(source, now); break;
            default: throw new ArgumentOutOfRangeException(nameof(action), action, null);
        }
    }
}
