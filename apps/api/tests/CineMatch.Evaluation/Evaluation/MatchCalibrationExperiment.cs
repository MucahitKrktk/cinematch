using System.Text;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Evaluation.Data;
using CineMatch.Evaluation.Recommenders;

namespace CineMatch.Evaluation.Evaluation;

public sealed record CurveBand(string Band, int Items, int Positives, double Rate);

/// <param name="ShownAs">Share of Home top-10 titles per display kind at this history depth (cold-start behaviour).</param>
public sealed record EvidenceLevelDisplay(int Signals, int Users, double None, double Early, double Personalized, double Strong, double Percent, int? PercentMin, int? PercentMedian, int? PercentMax);

public sealed record MatchCalibrationReport(
    string Engine,
    int TrainUsers, int HoldoutUsers, int TrainItems, int HoldoutItems,
    double ShareNothing, double ShareEarly, double ShareConfident,
    IReadOnlyList<double> Cuts,
    IReadOnlyList<CurveBand> OldCurve,
    IReadOnlyList<CurveBand> NewCurve,
    IReadOnlyList<CurveBand> NewCurveWide,
    IReadOnlyList<EvidenceLevelDisplay> Levels,
    CalibrationAssessment Assessment,
    IReadOnlyList<string> StatisticalReasons);

/// <summary>
/// Phase 13C match calibration on the frozen benchmark. The table is fitted on the training half of the users (even index) and the
/// curve is measured on the other half, so nothing is judged on data it was fitted on. Ranking is never touched: the experiment reads
/// the recommendations B3 already produced and only asks what would be displayed next to them.
/// </summary>
public static class MatchCalibrationExperiment
{
    private const int ListDepth = 50;
    private static readonly int[] LevelSignals = [0, 5, 10, 20, 50, 500];

    public static MatchCalibrationReport Run(EvalDataset data, V2Recommender engine)
    {
        var splits = OfflineEvaluator.Splits(data);
        var train = new List<(double Affinity, double Confidence, MatchState State, bool Positive, int? OldMatch)>();
        var holdout = new List<(double Affinity, double Confidence, MatchState State, bool Positive, int? OldMatch)>();
        for (var i = 0; i < splits.Count; i++)
        {
            var s = splits[i];
            var target = i % 2 == 0 ? train : holdout;
            foreach (var r in engine.RecommendDetailed(data, s.History, Surface.ForYou, ListDepth, s.Now))
                target.Add((r.Score.Affinity, r.Score.Confidence, r.Score.State, s.Relevant.Contains(r.Score.MediaId), r.Score.PersonalMatch));
        }

        var fitSamples = train.Where(x => x.State == MatchState.Confident).Select(x => (x.Affinity, x.Positive)).ToList();
        var table = MatchCalibrationTable.Fit(fitSamples, CalibrationSource.Synthetic, "frozen-benchmark-even-users");

        var confident = holdout.Where(x => x.State == MatchState.Confident).ToList();
        IReadOnlyList<CurveBand> Curve(int width) => Enumerable.Range(0, 50 / width)
            .Select(k => (From: 50 + k * width, To: Math.Min(99, 50 + (k + 1) * width - 1)))
            .Select(b =>
            {
                var items = confident.Where(x => Percent(x) is { } p && p >= b.From && p <= b.To).ToList();
                return new CurveBand($"{b.From}–{b.To}", items.Count, items.Count(x => x.Positive), items.Count == 0 ? 0 : items.Count(x => x.Positive) / (double)items.Count);
            }).ToList();
        int? Percent((double Affinity, double Confidence, MatchState State, bool Positive, int? OldMatch) x) =>
            MatchPresenter.Present(x.Affinity, x.Confidence, x.State, table, MatchDisplayMode.Percent).Percent;

        // What V2 showed before this layer (13B.3): personal match = 50 + 49·affinity, ten-point bands.
        var oldCurve = holdout.Where(x => x.OldMatch is not null).GroupBy(x => Math.Min(9, x.OldMatch!.Value / 10)).OrderBy(g => g.Key)
            .Select(g => new CurveBand($"{g.Key * 10}–{(g.Key == 9 ? 99 : g.Key * 10 + 9)}", g.Count(), g.Count(x => x.Positive), g.Count(x => x.Positive) / (double)g.Count())).ToList();

        var narrow = Curve(10);
        var wide = Curve(25);
        var bands = narrow.Select(b => new CalibrationBand(int.Parse(b.Band.Split('–')[0]), int.Parse(b.Band.Split('–')[1]), b.Items, b.Positives)).ToList();
        var assessment = table.Assess(bands);
        var statistical = table.Assess(bands, minItemsPerBand: 2_000, minPositivesPerBand: 50).Reasons.Where(r => !r.Contains("not real user outcomes")).ToList();

        var total = (double)holdout.Count;
        return new MatchCalibrationReport(engine.Name, (splits.Count + 1) / 2, splits.Count / 2, train.Count, holdout.Count,
            holdout.Count(x => x.State == MatchState.NotEnoughEvidence) / total, holdout.Count(x => x.State == MatchState.LowConfidence) / total, confident.Count / total,
            table.Cuts, oldCurve, narrow, wide, Levels(data, engine, table), assessment, statistical);
    }

    /// <summary>Cold start to heavy user (the levels protocol): what would sit next to the Home top-10 at each history depth?</summary>
    private static IReadOnlyList<EvidenceLevelDisplay> Levels(EvalDataset data, V2Recommender engine, MatchCalibrationTable table)
    {
        var users = data.Users.Where(u => u.Events.Count >= LevelsExperiment.TestStart + LevelsExperiment.Window).ToList();
        var result = new List<EvidenceLevelDisplay>();
        foreach (var level in LevelSignals)
        {
            var displays = new List<MatchDisplay>();
            foreach (var user in users)
                foreach (var r in engine.RecommendDetailed(data, user.Events.Take(level).ToList(), Surface.Home, 10, user.Events[LevelsExperiment.TestStart].AtUtc))
                    displays.Add(MatchPresenter.Present(r.Score, table, MatchDisplayMode.Percent));
            double Share(Func<MatchDisplay, bool> f) => displays.Count(f) / (double)displays.Count;
            var percents = displays.Where(d => d.Percent is not null).Select(d => d.Percent!.Value).Order().ToList();
            result.Add(new EvidenceLevelDisplay(level, users.Count,
                Share(d => d.Kind == MatchKind.None), Share(d => d.Label == MatchLabel.Early), Share(d => d.Kind == MatchKind.Percent && d.Label == MatchLabel.Personalized),
                Share(d => d.Label == MatchLabel.Strong), Share(d => d.Kind == MatchKind.Percent),
                percents.Count == 0 ? null : percents[0], percents.Count == 0 ? null : percents[percents.Count / 2], percents.Count == 0 ? null : percents[^1]));
        }
        return result;
    }

    public static string Markdown(MatchCalibrationReport r)
    {
        static string Rows(IEnumerable<CurveBand> bands) => string.Concat(bands.Select(b => $"| {b.Band} | {b.Items} | {b.Positives} | {b.Rate:P2} |\n"));
        var md = new StringBuilder("# Match calibration (Phase 13C)\n\n");
        md.Append("Generated by `CineMatch.Evaluation match-calibration`. The display layer (`MatchPresenter`) reads the raw affinity, confidence and evidence state B3 already computed; ")
          .Append("**ranking is untouched** (B3 is frozen). The percentile table is fitted on the even-indexed users and every curve below is measured on the odd-indexed users.\n\n");
        md.Append($"- Fit: {r.TrainUsers} users, {r.TrainItems} shown items (top-{ListDepth} \"Sana özel\"); hold-out: {r.HoldoutUsers} users, {r.HoldoutItems} items.\n");
        md.Append($"- Evidence state of hold-out items: not enough evidence {r.ShareNothing:P1} (nothing shown), low confidence {r.ShareEarly:P1} (early label), confident {r.ShareConfident:P1} (percent/label).\n\n");
        md.Append("## Before (13B.3 personal match: 50 + 49·affinity), hold-out, ten-point bands\n\n| Match % | Items | Later liked | Rate |\n|---|---|---|---|\n").Append(Rows(r.OldCurve));
        md.Append("\n## After: calibrated percentage (confident items), ten-point bands\n\n| Match % | Items | Later liked | Rate |\n|---|---|---|---|\n").Append(Rows(r.NewCurve));
        md.Append("\nWider bands (25 points):\n\n| Match % | Items | Later liked | Rate |\n|---|---|---|---|\n").Append(Rows(r.NewCurveWide));
        md.Append("\n## Cold start to heavy user: what is shown next to the Home top-10\n\n| Signals | Users | Nothing | Early label | Personalized | Strong | Percent shown | Percent min / median / max |\n|---|---|---|---|---|---|---|---|\n");
        foreach (var l in r.Levels)
            md.Append($"| {l.Signals} | {l.Users} | {l.None:P0} | {l.Early:P0} | {l.Personalized:P0} | {l.Strong:P0} | {l.Percent:P0} | {(l.PercentMin is null ? "–" : $"{l.PercentMin} / {l.PercentMedian} / {l.PercentMax}")} |\n");
        md.Append($"\n## Production readiness of a percentage\n\n**{(r.Assessment.ProductionReady ? "READY" : "NOT READY — confidence labels stay on")}**\n\n");
        foreach (var reason in r.Assessment.Reasons) md.Append($"- {reason}\n");
        if (r.StatisticalReasons.Count == 0) md.Append("\nOn statistics alone (ignoring that the data is synthetic) the hold-out curve meets the readiness bar.\n");
        return md.ToString();
    }
}
