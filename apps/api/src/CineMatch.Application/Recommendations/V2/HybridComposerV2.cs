namespace CineMatch.Application.Recommendations.V2;

/// <summary>
/// Final top-K composition (Phase 13B.3), separate from candidate generation and scoring. Per block of ten the
/// <see cref="EngineV2Options.SlotPattern"/> assigns every position a role:
/// <list type="bullet">
/// <item><b>R</b> relevance — the best-scoring unchosen candidate (the ordinary ranking; a wide pool cannot demote it).
/// A candidate outside the popular head takes a relevance slot only with relative relevance at least
/// <see cref="EngineV2Options.TailRelevanceFloor"/>; otherwise it can enter through D, E or after the head is exhausted.</item>
/// <item><b>D</b> diversity — MMR (λ·relevance − (1 − λ)·similarity to the chosen titles) among candidates whose relative
/// relevance is at least <see cref="EngineV2Options.DiversityFloor"/>.</item>
/// <item><b>E</b> exploration — the best-scoring candidate from under-explored genres with relative relevance at least
/// <see cref="EngineV2Options.ExplorationFloor"/>.</item>
/// </list>
/// A slot without an eligible candidate falls back to relevance. Every slot respects the primary-genre cap of the block.
/// Relative relevance rr = (score − median) / (best − median): 1 for the best candidate, 0 for a typical one.
/// Pure and deterministic; each part can be switched off for ablations.
/// </summary>
public static class HybridComposerV2
{
    public const int BlockSize = 10;

    public sealed record Pick(ScoredTitleV2 Score, bool Exploration);

    public static IReadOnlyList<Pick> Compose(IReadOnlyList<ScoredTitleV2> ranked, CatalogIndexV2 index, IReadOnlySet<string> explore, int count) =>
        Compose(ranked, index, explore, _ => true, count);

    /// <param name="isHead">Candidate comes from the popular head (core lane); false = long-tail lane.</param>
    public static IReadOnlyList<Pick> Compose(IReadOnlyList<ScoredTitleV2> ranked, CatalogIndexV2 index, IReadOnlySet<string> explore, Func<Guid, bool> isHead, int count)
    {
        var o = index.Options;
        ValidatePattern(o.SlotPattern);
        count = Math.Min(count, ranked.Count);
        if (count <= 0) return [];

        double top = ranked[0].Score, median = ranked[ranked.Count / 2].Score;
        double Rr(ScoredTitleV2 r) => top > median ? (r.Score - median) / (top - median) : 1;
        var diversityFloor = o.UseRelevanceFloor ? o.DiversityFloor : double.NegativeInfinity;
        var explorationFloor = o.UseRelevanceFloor ? o.ExplorationFloor : double.NegativeInfinity;
        var tailFloor = o.UseRelevanceFloor ? o.TailRelevanceFloor : double.NegativeInfinity;

        var picks = new List<Pick>(count);
        var chosen = new HashSet<Guid>();
        var chosenTitles = new List<TitleFeatures>();
        var perGenre = new Dictionary<string, int>(StringComparer.Ordinal);
        var cap = Math.Max(1, (int)Math.Floor(o.MaxPrimaryGenreShare * BlockSize));
        var explorers = explore.Count == 0 ? [] : ranked.Where(r => PrimaryGenre(index.Titles[r.MediaId]) is { } g && explore.Contains(g)).ToList();
        var eligibleForDiversity = ranked.TakeWhile(r => Rr(r) >= diversityFloor).ToList(); // ranked is sorted: a prefix

        while (picks.Count < count)
        {
            if (picks.Count % BlockSize == 0) perGenre.Clear();
            var role = o.SlotPattern[picks.Count % BlockSize];
            Pick? pick = null;

            if (role == 'E' && o.UseExplorationSlot &&
                explorers.FirstOrDefault(r => Available(r) && Rr(r) >= explorationFloor) is { } explored)
                pick = new Pick(explored, true);

            if (pick is null && role == 'D' && o.UseDiversitySlot && BestMmr() is { } diverse)
                pick = new Pick(diverse, false);

            pick ??= ranked.FirstOrDefault(r => Available(r) && (isHead(r.MediaId) || Rr(r) >= tailFloor)) is { } best ? new Pick(best, false) : null;
            pick ??= ranked.FirstOrDefault(Available) is { } tail ? new Pick(tail, false) : null; // head exhausted: the tail fills
            pick ??= ranked.FirstOrDefault(r => !chosen.Contains(r.MediaId)) is { } rest ? new Pick(rest, false) : null; // cap relaxed: narrow pool
            if (pick is null) break;

            var title = index.Titles[pick.Score.MediaId];
            chosen.Add(pick.Score.MediaId);
            chosenTitles.Add(title);
            if (PrimaryGenre(title) is { } genre) perGenre[genre] = perGenre.GetValueOrDefault(genre) + 1;
            picks.Add(pick);
        }
        return picks;

        bool Available(ScoredTitleV2 r) => !chosen.Contains(r.MediaId) && UnderCap(index.Titles[r.MediaId]);
        bool UnderCap(TitleFeatures t) => PrimaryGenre(t) is not { } g || perGenre.GetValueOrDefault(g) < cap;

        ScoredTitleV2? BestMmr()
        {
            ScoredTitleV2? best = null;
            var bestValue = double.NegativeInfinity;
            foreach (var r in eligibleForDiversity)
            {
                if (!Available(r)) continue;
                var title = index.Titles[r.MediaId];
                var mask = index.GenreMask(title);
                var similarity = 0.0;
                foreach (var c in chosenTitles) similarity = Math.Max(similarity, RerankerV2.Similarity(title, c, mask, index.GenreMask(c)));
                var value = o.DiversityLambda * Math.Min(1, Rr(r)) - (1 - o.DiversityLambda) * similarity;
                if (value > bestValue) // ranked order breaks ties: the better-scoring candidate wins
                {
                    best = r;
                    bestValue = value;
                }
            }
            return best;
        }
    }

    public static void ValidatePattern(string pattern)
    {
        if (pattern.Length != BlockSize || pattern.Any(c => c is not ('R' or 'D' or 'E')))
            throw new ArgumentException($"Slot pattern must be {BlockSize} characters of R, D or E, got '{pattern}'.");
    }

    private static string? PrimaryGenre(TitleFeatures t) => t.Genres.Count > 0 ? t.Genres[0] : null;
}
