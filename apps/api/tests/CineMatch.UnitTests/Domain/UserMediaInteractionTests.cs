using CineMatch.Domain.Common;
using CineMatch.Domain.Interactions;

namespace CineMatch.UnitTests.Domain;

public sealed class UserMediaInteractionTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Rating_marks_as_watched_and_removes_from_watchlist()
    {
        var interaction = UserMediaInteraction.Start(Guid.NewGuid(), Guid.NewGuid());
        interaction.AddToWatchlist(InteractionSource.Home, Now);

        interaction.Rate(8, InteractionSource.Detail, Now);

        Assert.True(interaction.IsWatched);
        Assert.False(interaction.InWatchlist);
        Assert.Equal((byte)8, interaction.Rating);
        Assert.Equal(
            [InteractionType.WatchlistAdded, InteractionType.Watched, InteractionType.WatchlistRemoved, InteractionType.Rated],
            interaction.PendingEvents.Select(e => e.Type));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void Rating_outside_scale_is_rejected(byte rating)
    {
        var interaction = UserMediaInteraction.Start(Guid.NewGuid(), Guid.NewGuid());

        Assert.Throws<DomainException>(() => interaction.Rate(rating, InteractionSource.Detail, Now));
        Assert.Empty(interaction.PendingEvents);
    }

    [Fact]
    public void Repeating_the_same_state_does_not_emit_duplicate_events()
    {
        var interaction = UserMediaInteraction.Start(Guid.NewGuid(), Guid.NewGuid());

        interaction.React(Reaction.Like, InteractionSource.Swipe, Now);
        interaction.React(Reaction.Like, InteractionSource.Swipe, Now);

        Assert.Single(interaction.PendingEvents);
    }
}
