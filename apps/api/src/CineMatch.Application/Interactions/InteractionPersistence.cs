using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Domain.Interactions;

namespace CineMatch.Application.Interactions;

internal static class InteractionPersistence
{
    /// <summary>Moves the aggregate's pending events into the append-only log (saved in the same unit of work).</summary>
    public static void CollectEvents(this IAppDbContext db, UserMediaInteraction interaction)
    {
        db.InteractionEvents.AddRange(interaction.PendingEvents);
        interaction.ClearPendingEvents();
    }
}
