using CineMatch.Domain.Interactions;
using CineMatch.Domain.Recommendations;

namespace CineMatch.Application.Recommendations.Analytics;

/// <summary>One title in a list at a moment: served (V1, real) or suggested by a shadow engine (never shown).</summary>
public sealed record ListedItem(Guid UserId, Guid MediaId, RecommendationSurface Surface, int Position, DateTime ShownAtUtc, string Engine, int? MatchPercent = null);

public sealed record InteractionRow(Guid UserId, Guid MediaId, InteractionType Type, InteractionSource Source, DateTime AtUtc);

/// <param name="Subset">"all", or within paired moments: "shared" (in both lists), "only" (in this engine's list only).</param>
/// <param name="Listed">Items in the group before exclusions; <paramref name="Immature"/> = window not over yet; <paramref name="Ineligible"/> = the user already had a state on the title before the moment.</param>
public sealed record OutcomeGroup(
    string Engine, string Surface, string Subset, bool Exposed, int Listed, int Immature, int Ineligible, int Eligible,
    Proportion Liked, Proportion Disliked, Proportion Watchlisted, Proportion SwipeLiked, Proportion SwipeDisliked, Proportion AnyOutcome, Summary HoursToFirstOutcome);

public sealed record OutcomeReport(
    TimeSpan Window, DateTime AsOfUtc, int MinSample, int PairedMoments, int ServedMoments, int ShadowMoments, IReadOnlyList<OutcomeGroup> Groups,
    int ServedItemsBeforeImpression, int ServedItems);

/// <summary>
/// Joins list items with the interaction log inside a time window after the moment they were listed.
/// <para>
/// For served lists (V1) the outcome is "what the user did after being shown it" (exposure outcomes). For shadow lists (V2) the user never
/// saw them: their outcome is only "did the user later engage with a title the engine would have suggested" — an offline counterfactual
/// diagnostic, NOT a click-through rate and NOT evidence that showing them would work. Groups therefore carry <c>Exposed</c>, and the
/// paired-moment comparison (same user, surface and moment) is the only like-for-like view.
/// </para>
/// Rules: an outcome must happen strictly after the moment and within the window; a title the user already had a state on (liked, disliked,
/// favorited, watched, watchlisted, rated) before the moment is excluded (interaction-before-impression); items whose window has not
/// finished are excluded (immature). Rates below the minimum sample are withheld.
/// </summary>
public static class OutcomeAttribution
{
    public const string ServedEngine = "v1";

    private static readonly InteractionType[] StateTypes =
        [InteractionType.Liked, InteractionType.Disliked, InteractionType.Favorited, InteractionType.Watched, InteractionType.WatchlistAdded, InteractionType.Rated];

    private static readonly InteractionType[] OutcomeTypes = [InteractionType.Liked, InteractionType.Disliked, InteractionType.WatchlistAdded];

    public static OutcomeReport Build(
        IReadOnlyList<ListedItem> served, IReadOnlyList<ListedItem> shadow, IReadOnlyList<InteractionRow> interactions, TimeSpan window, DateTime asOfUtc,
        int minSample = Proportion.DefaultMinSample)
    {
        var events = interactions.GroupBy(e => (e.UserId, e.MediaId)).ToDictionary(g => g.Key, g => g.OrderBy(e => e.AtUtc).ToArray());
        var servedMoments = served.GroupBy(i => (i.UserId, i.Surface, i.ShownAtUtc)).ToDictionary(g => g.Key, g => g.Select(i => i.MediaId).ToHashSet());
        var shadowMoments = shadow.GroupBy(i => (i.UserId, i.Surface, i.ShownAtUtc)).ToDictionary(g => g.Key, g => g.Select(i => i.MediaId).ToHashSet());
        var paired = servedMoments.Keys.Where(shadowMoments.ContainsKey).ToHashSet();

        Evaluated Eval(ListedItem item) => Evaluate(item, events, window, asOfUtc);
        var groups = new List<OutcomeGroup>();
        foreach (var surface in new[] { "All" }.Concat(Enum.GetNames<RecommendationSurface>()))
        {
            bool Surface(ListedItem i) => surface == "All" || i.Surface.ToString() == surface;
            bool Paired(ListedItem i) => paired.Contains((i.UserId, i.Surface, i.ShownAtUtc));
            bool InOther(ListedItem i, Dictionary<(Guid, RecommendationSurface, DateTime), HashSet<Guid>> other) =>
                other.TryGetValue((i.UserId, i.Surface, i.ShownAtUtc), out var set) && set.Contains(i.MediaId);

            var v1 = served.Where(Surface).ToList();
            var v1Paired = v1.Where(Paired).ToList();
            var v2Paired = shadow.Where(Surface).Where(Paired).ToList();

            groups.Add(Group("v1", surface, "all", true, v1, Eval, minSample));
            groups.Add(Group("v1", surface, "paired-moments", true, v1Paired, Eval, minSample));
            groups.Add(Group("v2-b3", surface, "paired-moments", false, v2Paired, Eval, minSample));
            groups.Add(Group("both", surface, "shared", true, v1Paired.Where(i => InOther(i, shadowMoments)).ToList(), Eval, minSample));
            groups.Add(Group("v1", surface, "only", true, v1Paired.Where(i => !InOther(i, shadowMoments)).ToList(), Eval, minSample));
            groups.Add(Group("v2-b3", surface, "only", false, v2Paired.Where(i => !InOther(i, servedMoments)).ToList(), Eval, minSample));
        }

        var before = served.Count(i => Eval(i).PriorState);
        return new OutcomeReport(window, asOfUtc, minSample, paired.Count, servedMoments.Count, shadowMoments.Count, groups, before, served.Count);
    }

    internal sealed record Evaluated(bool PriorState, bool Mature, bool Liked, bool Disliked, bool Watchlisted, bool SwipeLiked, bool SwipeDisliked, double? HoursToFirst);

    internal static Evaluated Evaluate(ListedItem item, Dictionary<(Guid, Guid), InteractionRow[]> events, TimeSpan window, DateTime asOfUtc)
    {
        var mature = item.ShownAtUtc + window <= asOfUtc;
        if (!events.TryGetValue((item.UserId, item.MediaId), out var log)) return new Evaluated(false, mature, false, false, false, false, false, null);
        var prior = log.Any(e => e.AtUtc < item.ShownAtUtc && StateTypes.Contains(e.Type));
        var inWindow = log.Where(e => e.AtUtc > item.ShownAtUtc && e.AtUtc <= item.ShownAtUtc + window).ToList();
        var first = inWindow.Where(e => OutcomeTypes.Contains(e.Type)).OrderBy(e => e.AtUtc).FirstOrDefault();
        return new Evaluated(prior, mature,
            inWindow.Any(e => e.Type == InteractionType.Liked), inWindow.Any(e => e.Type == InteractionType.Disliked), inWindow.Any(e => e.Type == InteractionType.WatchlistAdded),
            inWindow.Any(e => e.Type == InteractionType.Liked && e.Source == InteractionSource.Swipe), inWindow.Any(e => e.Type == InteractionType.Disliked && e.Source == InteractionSource.Swipe),
            first is null ? null : (first.AtUtc - item.ShownAtUtc).TotalHours);
    }

    private static OutcomeGroup Group(string engine, string surface, string subset, bool exposed, IReadOnlyList<ListedItem> items, Func<ListedItem, Evaluated> eval, int minSample)
    {
        var evaluated = items.Select(eval).ToList();
        var immature = evaluated.Count(e => !e.Mature);
        var ineligible = evaluated.Count(e => e.Mature && e.PriorState);
        var eligible = evaluated.Where(e => e.Mature && !e.PriorState).ToList();
        Proportion P(Func<Evaluated, bool> f) => new(eligible.Count(f), eligible.Count, minSample);
        var hours = eligible.Where(e => e.HoursToFirst is not null).Select(e => e.HoursToFirst!.Value).ToList();
        return new OutcomeGroup(engine, surface, subset, exposed, items.Count, immature, ineligible, eligible.Count,
            P(e => e.Liked), P(e => e.Disliked), P(e => e.Watchlisted), P(e => e.SwipeLiked), P(e => e.SwipeDisliked), P(e => e.HoursToFirst is not null),
            Summary.Of(hours, minSample));
    }
}
