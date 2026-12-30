using CineMatch.Application.Recommendations;
using CineMatch.Domain.Interactions;

namespace CineMatch.UnitTests.Application;

public sealed class TasteProfileTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Weights_reflect_opinion_strength_and_ignore_skips()
    {
        UserMediaInteraction State(Action<UserMediaInteraction> apply)
        {
            var s = UserMediaInteraction.Start(Guid.NewGuid(), Guid.NewGuid());
            apply(s);
            return s;
        }

        Assert.Equal(1.0, TasteProfile.WeightOf(State(s => s.React(Reaction.Like, InteractionSource.Swipe, Now))));
        Assert.Equal(0.25, TasteProfile.WeightOf(State(s => s.MarkWatched(InteractionSource.Swipe, Now))));
        Assert.Equal(1.5, TasteProfile.WeightOf(State(s =>
        {
            s.MarkWatched(InteractionSource.Swipe, Now);
            s.React(Reaction.Like, InteractionSource.Swipe, Now);
        }))); // seen and loved outweighs "this is my kind of film"
        Assert.Equal(0.5, TasteProfile.WeightOf(State(s => s.AddToWatchlist(InteractionSource.Swipe, Now))));
        Assert.Equal(0, TasteProfile.WeightOf(State(s => s.Skip(InteractionSource.Swipe, Now))));
    }

    [Fact]
    public void Disliking_a_title_says_nothing_about_its_genres()
    {
        UserMediaInteraction State(Action<UserMediaInteraction> apply)
        {
            var s = UserMediaInteraction.Start(Guid.NewGuid(), Guid.NewGuid());
            apply(s);
            return s;
        }

        Assert.Equal(0, TasteProfile.WeightOf(State(s => s.React(Reaction.Dislike, InteractionSource.Swipe, Now))));
        Assert.Equal(0, TasteProfile.WeightOf(State(s =>
        {
            s.MarkWatched(InteractionSource.Swipe, Now);
            s.React(Reaction.Dislike, InteractionSource.Swipe, Now);
        })));
        Assert.Equal(0, TasteProfile.WeightOf(State(s =>
        {
            s.MarkWatched(InteractionSource.Swipe, Now);
            s.Rate(2, InteractionSource.Swipe, Now);
        }))); // a poor rating is a verdict on the title too

        // One drama turned down, another liked: drama is a liked genre, exactly as if the first had never been shown.
        var disliked = new TasteSignal(Guid.NewGuid(), "Eşref Tek", ["Dram"],
            TasteProfile.WeightOf(State(s => s.React(Reaction.Dislike, InteractionSource.Swipe, Now))));
        var liked = new TasteSignal(Guid.NewGuid(), "Kurtlar Vadisi", ["Aksiyon", "Macera", "Dram"], 1);
        Assert.Equal(TasteProfile.From([liked]).AffinityFor("Dram"), TasteProfile.From([disliked, liked]).AffinityFor("Dram"));
    }

    [Fact]
    public void Affinity_sign_follows_signals_and_confidence_grows_with_evidence()
    {
        var profile = TasteProfile.From(
        [
            new TasteSignal(Guid.NewGuid(), "A", ["Suç", "Dram"], 1),
            new TasteSignal(Guid.NewGuid(), "B", ["Romantik"], -1.2),
            new TasteSignal(Guid.NewGuid(), "C", ["Belgesel"], 0.25),
        ]);

        Assert.True(profile.AffinityFor("Suç") > 0);
        Assert.True(profile.AffinityFor("Romantik") < 0);
        Assert.Equal(0, profile.AffinityFor("Western"));
        Assert.Equal(2, profile.SignalCount); // the weak "watched" signal is not counted as evidence
        Assert.Equal(MatchConfidence.Low, profile.Confidence);
        Assert.True(profile.IsUnexplored(["Western", "Animasyon"]));
        Assert.Equal(MatchConfidence.None, TasteProfile.Empty.Confidence);
    }

    [Fact]
    public void Most_similar_positive_prefers_overlap_then_strength_and_skips_the_title_itself()
    {
        var self = Guid.NewGuid();
        var taste = TasteProfile.From([
            new TasteSignal(self, "Self", ["Dram", "Suç", "Gerilim"], 2),
            new TasteSignal(Guid.NewGuid(), "Strong two", ["Dram", "Suç"], 2),
            new TasteSignal(Guid.NewGuid(), "Weak three", ["Dram", "Suç", "Gerilim"], 1),
            new TasteSignal(Guid.NewGuid(), "Other two", ["Suç", "Gerilim"], 1),
        ]);

        Assert.Equal("Weak three", taste.MostSimilarPositive(self, ["Dram", "Suç", "Gerilim"], 2));
        Assert.Equal("Strong two", taste.MostSimilarPositive(self, ["Dram", "Suç"], 2)); // same overlap: the stronger signal wins
        Assert.Equal("Self", taste.MostSimilarPositive(Guid.NewGuid(), ["Dram", "Suç", "Gerilim", "Gerilim"], 2));
        Assert.Null(taste.MostSimilarPositive(Guid.NewGuid(), ["Dram", "Komedi"], 2));
    }
}
