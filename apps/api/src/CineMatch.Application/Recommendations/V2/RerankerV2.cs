namespace CineMatch.Application.Recommendations.V2;

/// <summary>
/// Deterministic list composition after scoring: MMR (λ·relevance − (1 − λ)·max similarity to the chosen titles;
/// similarity = 0.6·genre Jaccard + 0.3·shared director + 0.1·same type), a primary-genre cap per block of ten, a taste
/// slot (position 5 of each block) and one exploration slot every <see cref="EngineV2Options.ExplorationEvery"/>
/// positions. Each part can be switched off.
/// </summary>
public static class RerankerV2
{
    public sealed record Pick(ScoredTitleV2 Score, bool Exploration);

    private const int BlockSize = 10;
    private const int MinDepth = 100;

    private const int TasteSlotPosition = 4; // 0-based within a block

    /// <param name="personal">The profile has enough evidence for a taste slot.</param>
    public static IReadOnlyList<Pick> Compose(IReadOnlyList<ScoredTitleV2> ranked, CatalogIndexV2 index, IReadOnlySet<string> explore, bool personal, int count)
    {
        var o = index.Options;
        count = Math.Min(count, ranked.Count);
        var tasteSlot = o.UseTasteSlot && personal && ranked.Count > 0;
        if (!o.UseDiversityRerank && explore.Count == 0 && !tasteSlot) return ranked.Take(count).Select(r => new Pick(r, false)).ToList();

        // Only the head is re-ranked (relevance never drops by more than the depth); exploration may reach further.
        var depth = Math.Min(ranked.Count, Math.Max(MinDepth, 2 * count));
        var head = ranked.Take(depth).Select(r => new Item(r, index.Titles[r.MediaId], index.GenreMask(index.Titles[r.MediaId]))).ToList();
        double max = head.Max(i => i.Score.Score), min = head.Min(i => i.Score.Score);
        foreach (var i in head) i.Relevance = max > min ? (i.Score.Score - min) / (max - min) : 1;

        var picks = new List<Pick>(count);
        var chosen = new HashSet<Guid>();
        var perGenre = new Dictionary<string, int>(StringComparer.Ordinal);
        var cap = Math.Max(1, (int)Math.Floor(o.MaxPrimaryGenreShare * BlockSize));
        var explorers = explore.Count == 0 ? [] : ranked.Where(r => PrimaryGenre(index.Titles[r.MediaId]) is { } g && explore.Contains(g)).ToList();
        // Strongly personal = within TasteSlotRelative of the strongest (positive) affinity; ranked by overall score.
        var tasteThreshold = tasteSlot ? o.TasteSlotRelative * ranked.Max(r => r.Affinity) : 0;
        var personalPicks = tasteSlot && tasteThreshold > 0 ? ranked.Where(r => r.Affinity >= tasteThreshold).ToList() : [];

        while (picks.Count < count)
        {
            if (picks.Count % BlockSize == 0) perGenre.Clear();
            Pick? pick = null;
            if (explorers.Count > 0 && (picks.Count + 1) % o.ExplorationEvery == 0 &&
                explorers.FirstOrDefault(r => !chosen.Contains(r.MediaId) && UnderCap(index.Titles[r.MediaId])) is { } explored)
                pick = new Pick(explored, true);

            if (pick is null && personalPicks.Count > 0 && picks.Count % BlockSize == TasteSlotPosition &&
                personalPicks.FirstOrDefault(r => !chosen.Contains(r.MediaId) && UnderCap(index.Titles[r.MediaId])) is { } personalPick)
                pick = new Pick(personalPick, false);
            if (pick is null && o.UseDiversityRerank && (Best(respectCap: true) ?? Best(respectCap: false)) is { } diverse)
                pick = new Pick(diverse, false);
            // Plain relevance order (re-ranking off, or the re-ranked head is exhausted).
            if (pick is null && ranked.FirstOrDefault(r => !chosen.Contains(r.MediaId)) is { } next)
                pick = new Pick(next, false);
            if (pick is null) break;

            chosen.Add(pick.Score.MediaId);
            var title = index.Titles[pick.Score.MediaId];
            if (PrimaryGenre(title) is { } genre) perGenre[genre] = perGenre.GetValueOrDefault(genre) + 1;
            picks.Add(pick);
            if (o.UseDiversityRerank)
            {
                var mask = index.GenreMask(title);
                foreach (var i in head.Where(i => !chosen.Contains(i.Score.MediaId)))
                    i.MaxSimilarity = Math.Max(i.MaxSimilarity, Similarity(i, title, mask));
            }
        }
        return picks;

        ScoredTitleV2? Best(bool respectCap)
        {
            Item? best = null;
            double bestValue = double.NegativeInfinity;
            foreach (var i in head)
            {
                if (chosen.Contains(i.Score.MediaId) || (respectCap && !UnderCap(i.Title))) continue;
                var value = o.MmrLambda * i.Relevance - (1 - o.MmrLambda) * i.MaxSimilarity;
                if (value > bestValue || (value == bestValue && best is not null && i.Score.MediaId.CompareTo(best.Score.MediaId) < 0))
                {
                    best = i;
                    bestValue = value;
                }
            }
            return best?.Score;
        }

        bool UnderCap(TitleFeatures t) => PrimaryGenre(t) is not { } g || perGenre.GetValueOrDefault(g) < cap;
    }

    public static double Similarity(TitleFeatures a, TitleFeatures b, ulong maskA, ulong maskB)
    {
        var union = System.Numerics.BitOperations.PopCount(maskA | maskB);
        var genre = union == 0 ? 0 : System.Numerics.BitOperations.PopCount(maskA & maskB) / (double)union;
        var director = a.Directors.Count > 0 && a.Directors.Any(b.Directors.Contains) ? 1 : 0;
        var type = a.Type == b.Type ? 1 : 0;
        return 0.6 * genre + 0.3 * director + 0.1 * type;
    }

    private static double Similarity(Item i, TitleFeatures chosen, ulong chosenMask) => Similarity(i.Title, chosen, i.Mask, chosenMask);

    private static string? PrimaryGenre(TitleFeatures t) => t.Genres.Count > 0 ? t.Genres[0] : null;

    private sealed class Item(ScoredTitleV2 score, TitleFeatures title, ulong mask)
    {
        public ScoredTitleV2 Score { get; } = score;
        public TitleFeatures Title { get; } = title;
        public ulong Mask { get; } = mask;
        public double Relevance { get; set; }
        public double MaxSimilarity { get; set; }
    }
}
