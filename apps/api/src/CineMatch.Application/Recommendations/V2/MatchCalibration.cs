namespace CineMatch.Application.Recommendations.V2;

/// <summary>What is shown next to a recommendation: nothing, a confidence label, or a calibrated percentage.</summary>
public enum MatchKind
{
    None,
    Label,
    Percent,
}

/// <summary>Confidence label (clients localize it): early guess, personalized, strong.</summary>
public enum MatchLabel
{
    None,

    /// <summary>Little evidence: a first guess, no percentage.</summary>
    Early,

    /// <summary>Enough evidence for a personal match, no calibrated scale available.</summary>
    Personalized,

    /// <summary>Among the strongest personal matches shown (needs a calibration table for the tier).</summary>
    Strong,
}

public enum MatchDisplayMode
{
    /// <summary>Confidence labels only (default until a calibration table built from real outcomes exists).</summary>
    Label,

    /// <summary>Calibrated percentages where the evidence and the table allow it.</summary>
    Percent,
}

public sealed record MatchDisplay(MatchKind Kind, int? Percent, MatchLabel Label)
{
    public static readonly MatchDisplay Nothing = new(MatchKind.None, null, MatchLabel.None);
}

public enum CalibrationSource
{
    /// <summary>The frozen synthetic benchmark: validates the method, says nothing about real users.</summary>
    Synthetic,

    /// <summary>Impressions joined with later real outcomes.</summary>
    RealOutcomes,
}

/// <summary>Displayed-percentage band with the share of items that were later liked.</summary>
public sealed record CalibrationBand(int From, int To, int Items, int Positives)
{
    public double Rate => Items == 0 ? 0 : (double)Positives / Items;
}

/// <summary>Verdict of <see cref="MatchCalibrationTable.Assess"/>: may a percentage be shown to users?</summary>
public sealed record CalibrationAssessment(bool ProductionReady, IReadOnlyList<string> Reasons);

/// <summary>
/// Maps a raw personal affinity to its percentile among the items that were shown to users with enough evidence: a percentage is
/// then "how strong this match is compared with what we usually recommend to people like you", not a probability.
/// 99 monotone cut points (percentiles 1–99) plus how much data they were fitted on.
/// </summary>
public sealed class MatchCalibrationTable
{
    public const int Percentiles = 99;

    private readonly double[] _cuts;

    public MatchCalibrationTable(IReadOnlyList<double> cuts, CalibrationSource source, int samples, int positives, string version)
    {
        if (cuts.Count != Percentiles) throw new ArgumentException($"A table needs {Percentiles} cut points.", nameof(cuts));
        for (var i = 1; i < cuts.Count; i++)
            if (cuts[i] < cuts[i - 1]) throw new ArgumentException("Cut points must not decrease.", nameof(cuts));
        _cuts = [.. cuts];
        Source = source;
        Samples = samples;
        Positives = positives;
        Version = version;
    }

    public IReadOnlyList<double> Cuts => _cuts;
    public CalibrationSource Source { get; }
    public int Samples { get; }
    public int Positives { get; }
    public string Version { get; }

    /// <summary>Number of cut points at or below the affinity, 0–99.</summary>
    public int Percentile(double affinity)
    {
        int lo = 0, hi = _cuts.Length;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (_cuts[mid] <= affinity) lo = mid + 1; else hi = mid;
        }
        return lo;
    }

    public static MatchCalibrationTable Fit(IReadOnlyCollection<(double Affinity, bool Positive)> samples, CalibrationSource source, string version)
    {
        if (samples.Count < Percentiles + 1) throw new ArgumentException($"At least {Percentiles + 1} samples are needed.", nameof(samples));
        var ordered = samples.Select(s => s.Affinity).Order().ToArray();
        var cuts = Enumerable.Range(1, Percentiles).Select(p => ordered[Math.Min(ordered.Length - 1, (int)((long)p * ordered.Length / 100))]).ToArray();
        return new MatchCalibrationTable(cuts, source, samples.Count, samples.Count(s => s.Positive), version);
    }

    /// <summary>
    /// A percentage may be shown only if the table was fitted on real outcomes, every 10-point band of a hold-out has enough items
    /// and positives to be trusted, and later-liked rates never fall from one band to the next. Anything else keeps confidence labels.
    /// </summary>
    public CalibrationAssessment Assess(IReadOnlyList<CalibrationBand> holdout, int minItemsPerBand = 2_000, int minPositivesPerBand = 50)
    {
        var reasons = new List<string>();
        if (Source != CalibrationSource.RealOutcomes) reasons.Add($"table source is {Source}, not real user outcomes");
        if (holdout.Count == 0) reasons.Add("no hold-out bands");
        foreach (var band in holdout.Where(b => b.Items < minItemsPerBand || b.Positives < minPositivesPerBand))
            reasons.Add($"band {band.From}–{band.To}: {band.Items} items / {band.Positives} positives (needs {minItemsPerBand} / {minPositivesPerBand})");
        for (var i = 1; i < holdout.Count; i++)
            if (holdout[i].Rate < holdout[i - 1].Rate)
                reasons.Add($"rate falls from band {holdout[i - 1].From}–{holdout[i - 1].To} ({holdout[i - 1].Rate:P2}) to {holdout[i].From}–{holdout[i].To} ({holdout[i].Rate:P2})");
        return new CalibrationAssessment(reasons.Count == 0, reasons);
    }
}

/// <summary>
/// The display layer for V2 matches (Phase 13C). It reads what the engine already computed (raw affinity, profile confidence,
/// evidence state) and never feeds back into ranking: candidates are ranked before this runs, and nothing here is consulted by the ranker.
/// <list type="bullet">
/// <item>Not enough evidence → nothing (no fake match at cold start).</item>
/// <item>Low confidence → an "early" label, never a percentage.</item>
/// <item>Confident → a percentage only if the mode is <see cref="MatchDisplayMode.Percent"/> and a table is supplied; else a label.</item>
/// </list>
/// Percentage = 50 + 0.49 · percentile(affinity), capped at 50 + 49 · confidence: strong claims need strong evidence.
/// </summary>
public static class MatchPresenter
{
    /// <summary>Percentile from which a match is labelled <see cref="MatchLabel.Strong"/>.</summary>
    public const int StrongPercentile = 80;

    public static MatchDisplay Present(double affinity, double confidence, MatchState state, MatchCalibrationTable? table, MatchDisplayMode mode)
    {
        switch (state)
        {
            case MatchState.NotEnoughEvidence:
                return MatchDisplay.Nothing;
            case MatchState.LowConfidence:
                return new MatchDisplay(MatchKind.Label, null, MatchLabel.Early);
        }

        if (table is null) return new MatchDisplay(MatchKind.Label, null, MatchLabel.Personalized);
        var percentile = table.Percentile(affinity);
        if (mode == MatchDisplayMode.Label)
            return new MatchDisplay(MatchKind.Label, null, percentile >= StrongPercentile ? MatchLabel.Strong : MatchLabel.Personalized);

        var percent = Math.Min(50 + (int)Math.Round(0.49 * percentile), 50 + (int)Math.Floor(49 * Math.Clamp(confidence, 0, 1)));
        return new MatchDisplay(MatchKind.Percent, Math.Clamp(percent, 50, 99), percentile >= StrongPercentile ? MatchLabel.Strong : MatchLabel.Personalized);
    }

    /// <summary>Convenience for a scored title (state and confidence come from the profile that produced it).</summary>
    public static MatchDisplay Present(ScoredTitleV2 scored, MatchCalibrationTable? table, MatchDisplayMode mode) =>
        Present(scored.Affinity, scored.Confidence, scored.State, table, mode);
}
