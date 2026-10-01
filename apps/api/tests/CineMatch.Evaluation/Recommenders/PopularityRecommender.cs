using CineMatch.Evaluation.Data;

namespace CineMatch.Evaluation.Recommenders;

/// <summary>
/// Reference only (not an engine candidate): the most popular titles the user has not interacted with. Any
/// personalised engine should beat it on accuracy; it bounds how much of V1's result is plain popularity.
/// </summary>
public sealed class PopularityRecommender : IRecommender
{
    public string Name => "Popularity";

    public IReadOnlyList<Recommendation> Recommend(EvalDataset data, IReadOnlyList<EvalEvent> history, Surface surface, int count, DateTime nowUtc)
    {
        var seen = history.Select(e => e.MediaId).ToHashSet();
        return data.ByPopularity.Where(m => !seen.Contains(m.Id)).Take(count).Select(m => new Recommendation(m.Id, 0, m.Popularity)).ToList();
    }
}
