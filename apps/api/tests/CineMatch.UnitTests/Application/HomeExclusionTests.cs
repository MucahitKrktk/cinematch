using CineMatch.Application.Recommendations;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Interactions;

namespace CineMatch.UnitTests.Application;

/// <summary>Phase 13C: what Home's recommendation row hides — one rule for V1, the evaluator and the V2 shadow pipeline.</summary>
public sealed class HomeExclusionTests
{
    private static readonly DateTime Now = new(2026, 9, 30, 12, 0, 0, DateTimeKind.Utc);
    private static Guid Id(int i) => new($"00000000-0000-0000-0000-{i:D12}");

    private static UserMediaInteraction State(int media, Action<UserMediaInteraction> act)
    {
        var s = UserMediaInteraction.Start(Guid.Empty, Id(media));
        act(s);
        return s;
    }

    public static IEnumerable<object[]> Cases() =>
    [
        ["watched", (Action<UserMediaInteraction>)(s => s.MarkWatched(InteractionSource.Detail, Now)), true, true],
        ["disliked", (Action<UserMediaInteraction>)(s => s.React(Reaction.Dislike, InteractionSource.Detail, Now)), true, true],
        ["liked", (Action<UserMediaInteraction>)(s => s.React(Reaction.Like, InteractionSource.Detail, Now)), true, false],
        ["favorite", (Action<UserMediaInteraction>)(s => s.SetFavorite(true, InteractionSource.Detail, Now)), true, false],
        ["rated", (Action<UserMediaInteraction>)(s => s.Rate(8, InteractionSource.Detail, Now)), true, true], // rating implies watched
        ["watchlist", (Action<UserMediaInteraction>)(s => s.AddToWatchlist(InteractionSource.Detail, Now)), false, false],
        ["skipped only", (Action<UserMediaInteraction>)(s => s.Skip(InteractionSource.Swipe, Now)), false, false],
    ];

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_current_rule_hides_evaluated_titles_and_keeps_the_watchlist(string name, Action<UserMediaInteraction> act, bool current, bool legacy)
    {
        var state = State(1, act);
        Assert.True(HomeExclusion.IsExcluded(state) == current, $"{name}: current");
        Assert.True(HomeExclusion.IsExcluded(state, HomeExclusionMode.Legacy) == legacy, $"{name}: legacy");
    }

    [Fact]
    public void The_query_predicate_and_the_in_memory_rule_agree()
    {
        var compiled = HomeExclusion.CurrentPredicate.Compile();
        foreach (var args in Cases())
        {
            var state = State(1, (Action<UserMediaInteraction>)args[1]);
            Assert.Equal(HomeExclusion.IsExcluded(state), compiled(state));
        }
    }

    [Fact]
    public void The_V2_user_state_carries_both_rules()
    {
        var states = new[]
        {
            State(1, s => s.React(Reaction.Like, InteractionSource.Detail, Now)),
            State(2, s => s.MarkWatched(InteractionSource.Detail, Now)),
            State(3, s => s.AddToWatchlist(InteractionSource.Detail, Now)),
        };
        var user = UserStateV2.From(states, states.SelectMany(s => s.PendingEvents), "u");

        Assert.Equal([Id(1), Id(2)], user.HomeExcluded.Order());
        Assert.Equal([Id(2)], user.WatchedOrDisliked);
        Assert.DoesNotContain(Id(3), user.HomeExcluded);
        Assert.Contains(Id(3), user.Watchlist);
    }
}
