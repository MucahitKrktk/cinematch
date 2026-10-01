using CineMatch.Evaluation.Data;
using CineMatch.Evaluation.Recommenders;

namespace CineMatch.Evaluation.Personas;

/// <param name="Expectation">What a good recommender should do — the same bar for every engine.</param>
/// <param name="Value">The measured quantity behind the verdict (rounded for stable baselines).</param>
public sealed record PersonaCheck(string Persona, string Check, string Expectation, bool Passed, double Value, string Detail);

/// <summary>
/// Deterministic personas on the synthetic catalog. Expectations are product requirements written before V2, not
/// tuned to any engine; V1's failures are recorded in the baseline as failures, never hidden or skipped.
/// </summary>
public static class PersonaSuite
{
    private static readonly DateTime Start = SyntheticDataset.Epoch;

    public static IReadOnlyList<PersonaCheck> Run(IRecommender engine)
    {
        var catalog = SyntheticDataset.BuildCatalog();
        var data = new EvalDataset("persona-catalog", catalog.Media, []);
        var pool = data.ByPopularity.Take(V1Recommender.CandidatePoolSize).ToList();
        var checks = new List<PersonaCheck>();

        IReadOnlyList<Recommendation> Home(IReadOnlyList<EvalEvent> history, int count = 10) =>
            engine.Recommend(data, history, Surface.Home, count, history.Count == 0 ? Start : history[^1].AtUtc.AddMinutes(1));
        IReadOnlyList<Recommendation> Swipe(IReadOnlyList<EvalEvent> history) =>
            engine.Recommend(data, history, Surface.Swipe, 20, history.Count == 0 ? Start : history[^1].AtUtc.AddMinutes(1));
        EvalMedia M(Guid id) => data.ById[id];
        string Primary(Guid id) => M(id).Genres.FirstOrDefault() ?? "-";
        void Add(string persona, string check, string expectation, bool passed, double value, string detail) =>
            checks.Add(new PersonaCheck(persona, check, expectation, passed, Math.Round(value, 3), detail));

        // 1. Cold start
        var cold = Home([]);
        var coldMax = cold.Max(r => r.MatchPercent);
        Add("cold-start", "no-personal-claim", "Sinyal yokken kişisel eşleşme iddia edilmez: top-10 match% ≤ 70",
            coldMax <= 70, coldMax, $"match {cold.Min(r => r.MatchPercent)}–{coldMax}");
        var coldGenres = cold.Select(r => Primary(r.MediaId)).Distinct().Count();
        Add("cold-start", "diverse-start", "İlk öneriler en az 4 farklı birincil türden", coldGenres >= 4, coldGenres, $"{coldGenres} primary genres");

        // 2. Director fan ("Nolan"): a well-known director — the most titles among the 1,500 most popular, across genres.
        var director = data.ByPopularity.Take(1_500).SelectMany(m => m.Directors.Select(d => (d, m))).GroupBy(x => x.d)
            .Select(g => (Id: g.Key, Titles: g.Select(x => x.m).OrderByDescending(m => m.Popularity).ToList()))
            .Where(g => g.Titles.Select(m => m.Genres[0]).Distinct().Count() >= 2)
            .OrderByDescending(g => g.Titles.Count).ThenBy(g => g.Id).First();
        var liked = director.Titles.Take(4).ToList();
        var heldOut = director.Titles.Skip(liked.Count).Select(m => m.Id).ToHashSet();
        var fanHistory = Events(liked.Select(m => (m.Id, EvalAction.Like)));
        var fanRecs = Home(fanHistory, 20).Select(r => r.MediaId).ToList();
        var bestRank = fanRecs.Select((id, i) => (id, i)).Where(x => heldOut.Contains(x.id)).Select(x => x.i + 1).DefaultIfEmpty(0).Min();
        Add("director-fan", "other-films-surface", $"Aynı yönetmenin {liked.Count} filmini beğenene kalan filmlerinden biri Home top-20'de",
            bestRank > 0, bestRank, $"{director.Titles.Count} well-known titles ({string.Join("/", director.Titles.Select(m => m.Genres[0]).Distinct())}), {heldOut.Count} held out; best rank {(bestRank == 0 ? "none" : bestRank)}");

        // 3. Genre lover (horror)
        var horror = pool.Where(m => m.Genres[0] == "Korku").Take(10).ToList();
        var horrorRecs = Home(Events(horror.Select(m => (m.Id, EvalAction.Like))));
        var horrorShare = horrorRecs.Count(r => M(r.MediaId).Genres.Contains("Korku"));
        Add("genre-lover", "relevant", "10 korku beğenisi: top-10'un en az yarısı korku", horrorShare >= 5, horrorShare, $"{horrorShare}/10 horror");
        var horrorGenres = horrorRecs.Select(r => Primary(r.MediaId)).Distinct().Count();
        Add("genre-lover", "not-locked-in", "Top-10 en az 3 farklı birincil tür içerir (tek türe kilitlenmez)", horrorGenres >= 3, horrorGenres, $"{horrorGenres} primary genres");

        // 4. Mixed taste
        var mixed = new[] { "Komedi", "Bilim Kurgu", "Belgesel" }.SelectMany(g => pool.Where(m => m.Genres[0] == g).Take(4)).ToList();
        var mixedRecs = Home(Events(mixed.Select(m => (m.Id, EvalAction.Like))));
        var covered = new[] { "Komedi", "Bilim Kurgu", "Belgesel" }.Count(g => mixedRecs.Any(r => M(r.MediaId).Genres.Contains(g)));
        Add("mixed-taste", "covers-all-tastes", "Komedi + bilim kurgu + belgesel sevene top-10 üç türün hepsini içerir", covered == 3, covered, $"{covered}/3 tastes covered");

        // 5. Negative only
        var negatives = pool.Where(m => m.Genres[0] == "Korku").Take(4).Concat(pool.Where(m => m.Genres[0] == "Western").Take(4)).ToList();
        var negRecs = Home(Events(negatives.Select(m => (m.Id, EvalAction.Dislike))));
        var avoided = negRecs.Count(r => Primary(r.MediaId) is "Korku" or "Western");
        Add("negative-only", "avoids-disliked", "Yalnızca korku/western beğenmeyene top-10'da bu türler birincil olarak yok", avoided == 0, avoided, $"{avoided} disliked-genre titles");
        var coldQuality = cold.Average(r => (double)(M(r.MediaId).Rating ?? 6m));
        var negQuality = negRecs.Average(r => (double)(M(r.MediaId).Rating ?? 6m));
        Add("negative-only", "keeps-quality", "Olumsuz sinyal önerilerin kalitesini düşürmez (ortalama puan ≥ soğuk başlangıç − 0.3)",
            negQuality >= coldQuality - 0.3, negQuality - coldQuality, $"mean rating {negQuality:F2} vs cold {coldQuality:F2}");
        var negMax = negRecs.Max(r => r.MatchPercent);
        Add("negative-only", "match-scale", "Yalnızca olumsuz sinyalde en iyi önerinin match%'i soğuk başlangıçtakinden düşük değildir",
            negMax >= coldMax, negMax - coldMax, $"max match {negMax} vs cold {coldMax}");

        // 6. Five drama dislikes
        var dramas = pool.Where(m => m.Genres[0] == "Dram").Take(5).ToList();
        var dramaRecs = Home(Events(dramas.Select(m => (m.Id, EvalAction.Dislike))), 20);
        var dramaLeft = dramaRecs.Count(r => M(r.MediaId).Genres.Contains("Dram"));
        var dramaShareInPool = pool.Count(m => m.Genres.Contains("Dram")) / (double)pool.Count;
        Add("five-drama-dislikes", "drama-not-wiped", "5 dram beğenmemesi dramı silmez: top-20'de en az 2 dram içeren yapım",
            dramaLeft >= 2, dramaLeft, $"{dramaLeft}/20 contain Dram (pool share {dramaShareInPool:P0})");

        // 7. Heavy user (3,000 interactions from the latent model)
        var rng = new Random(SyntheticDataset.DefaultSeed + 7);
        var heavyTaste = SyntheticDataset.RandomTaste(rng, catalog);
        var heavyHistory = SyntheticDataset.Simulate(rng, catalog, new SyntheticDataset.SimulationIndex(catalog), heavyTaste, 3_000);
        var heavySwipe = Swipe(heavyHistory);
        var exploration = heavySwipe.Count(r => r.Exploration);
        Add("heavy-user", "still-explores", "3.000 etkileşimli kullanıcıya Swipe'ta hâlâ keşif kartı gelir (20'de ≥ 1)", exploration >= 1, exploration, $"{exploration} exploration cards");
        var heavyGenres = Home(heavyHistory).Select(r => Primary(r.MediaId)).Distinct().Count();
        Add("heavy-user", "diverse", "Ağır kullanıcının top-10'u en az 3 birincil tür içerir", heavyGenres >= 3, heavyGenres, $"{heavyGenres} primary genres");

        // 8. Repeated skip: the title Home would show first, skipped three times.
        var skipBase = Events(pool.Where(m => m.Genres[0] == "Aksiyon").Take(3).Select(m => (m.Id, EvalAction.Like)));
        var target = Home(skipBase)[0].MediaId;
        var skipHistory = skipBase.Concat(Enumerable.Range(1, 3).Select(i => new EvalEvent(target, EvalAction.Skip, skipBase[^1].AtUtc.AddHours(i)))).ToList();
        var homeAfter = Home(skipHistory).Select(r => r.MediaId).ToList();
        Add("repeated-skip", "home-respects-skips", "3 kez geçilen yapım Home top-10'da tekrar çıkmaz", !homeAfter.Contains(target),
            homeAfter.IndexOf(target) + 1, homeAfter.Contains(target) ? $"still #{homeAfter.IndexOf(target) + 1}" : "gone");
        var swipeAfter = Swipe(skipHistory).Select(r => r.MediaId).ToList();
        Add("repeated-skip", "swipe-respects-skips", "3 kez geçilen yapım Swipe'ta tekrar çıkmaz", !swipeAfter.Contains(target), swipeAfter.Contains(target) ? 1 : 0,
            swipeAfter.Contains(target) ? "shown again" : "gone");

        // 9. Taste drift: horror a year ago, comedy this month.
        var old = pool.Where(m => m.Genres[0] == "Korku").Skip(10).Take(8).Select(m => (m.Id, EvalAction.Like));
        var recent = pool.Where(m => m.Genres[0] == "Komedi").Skip(4).Take(8).Select(m => (m.Id, EvalAction.Like));
        var driftHistory = Events(old).Concat(Events(recent, Start.AddDays(365))).ToList();
        var driftRecs = Home(driftHistory);
        var comedy = driftRecs.Count(r => M(r.MediaId).Genres.Contains("Komedi"));
        var horrorNow = driftRecs.Count(r => M(r.MediaId).Genres.Contains("Korku"));
        Add("taste-drift", "recent-taste-leads", "Bir yıl önce korku, bu ay komedi beğenene top-10'da komedi korkudan fazladır",
            comedy > horrorNow, comedy - horrorNow, $"comedy {comedy} vs horror {horrorNow}");

        return checks;
    }

    private static List<EvalEvent> Events(IEnumerable<(Guid Id, EvalAction Action)> actions, DateTime? from = null) =>
        actions.Select((a, i) => new EvalEvent(a.Id, a.Action, (from ?? Start).AddHours(i))).ToList();
}
