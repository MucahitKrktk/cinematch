using CineMatch.Application.Recommendations.V2;

namespace CineMatch.UnitTests.Application;

/// <summary>Phase 13C: the display layer for V2 matches — no fake matches, labels before percentages, ranking untouched.</summary>
public sealed class MatchCalibrationTests
{
    /// <summary>Affinities 0.000 … 0.999 (uniform): percentile p sits at p / 100.</summary>
    private static MatchCalibrationTable Table(CalibrationSource source = CalibrationSource.RealOutcomes) =>
        MatchCalibrationTable.Fit(Enumerable.Range(0, 1_000).Select(i => (i / 1_000.0, i % 50 == 0)).ToList(), source, "test");

    [Fact]
    public void Cold_start_shows_nothing_even_with_a_table_and_percent_mode()
    {
        var display = MatchPresenter.Present(0.9, 0.0, MatchState.NotEnoughEvidence, Table(), MatchDisplayMode.Percent);
        Assert.Equal(MatchDisplay.Nothing, display);
    }

    [Fact]
    public void Little_evidence_gets_an_early_label_never_a_percentage()
    {
        var display = MatchPresenter.Present(0.95, 0.3, MatchState.LowConfidence, Table(), MatchDisplayMode.Percent);
        Assert.Equal(new MatchDisplay(MatchKind.Label, null, MatchLabel.Early), display);
    }

    [Fact]
    public void Without_a_table_a_confident_match_is_a_label()
    {
        var display = MatchPresenter.Present(0.95, 0.9, MatchState.Confident, table: null, MatchDisplayMode.Percent);
        Assert.Equal(new MatchDisplay(MatchKind.Label, null, MatchLabel.Personalized), display);
    }

    [Fact]
    public void Label_mode_never_shows_a_percentage_but_can_tell_strong_from_ordinary()
    {
        var table = Table();
        var strong = MatchPresenter.Present(0.95, 0.9, MatchState.Confident, table, MatchDisplayMode.Label);
        var ordinary = MatchPresenter.Present(0.30, 0.9, MatchState.Confident, table, MatchDisplayMode.Label);
        Assert.Equal(new MatchDisplay(MatchKind.Label, null, MatchLabel.Strong), strong);
        Assert.Equal(new MatchDisplay(MatchKind.Label, null, MatchLabel.Personalized), ordinary);
    }

    [Fact]
    public void Percentages_spread_over_50_to_99_and_rise_with_affinity()
    {
        var table = Table();
        var percents = Enumerable.Range(0, 100).Select(i => MatchPresenter.Present(i / 100.0, 0.99, MatchState.Confident, table, MatchDisplayMode.Percent).Percent!.Value).ToList();

        Assert.All(percents, p => Assert.InRange(p, 50, 99));
        Assert.Equal(percents.Order(), percents); // monotone in affinity
        Assert.Equal(5, percents.Select(p => p / 10).Distinct().Count()); // not piled into one band
        Assert.True(percents[^1] >= 95 && percents[0] <= 51);
    }

    [Fact]
    public void A_high_percentage_needs_high_confidence()
    {
        var table = Table();
        var thin = MatchPresenter.Present(0.99, 0.5, MatchState.Confident, table, MatchDisplayMode.Percent).Percent!.Value;
        var deep = MatchPresenter.Present(0.99, 0.97, MatchState.Confident, table, MatchDisplayMode.Percent).Percent!.Value;
        Assert.True(thin <= 74 && deep >= 95 && thin < deep);
    }

    [Fact]
    public void The_presenter_is_pure_and_the_ranking_does_not_depend_on_it()
    {
        // The ranker never reads MatchDisplay: presenting (in any mode, with or without a table) leaves ScoredTitleV2 untouched.
        var scored = new ScoredTitleV2(Guid.NewGuid(), 1.2, 0.5, 0.4, default, 0.8, MatchState.Confident, 70);
        var copy = scored with { };
        foreach (var mode in Enum.GetValues<MatchDisplayMode>())
        {
            Assert.Equal(MatchPresenter.Present(scored, Table(), mode), MatchPresenter.Present(scored, Table(), mode));
            Assert.Equal(copy, scored);
        }
    }

    [Fact]
    public void A_table_needs_monotone_cuts_and_enough_samples()
    {
        Assert.Throws<ArgumentException>(() => new MatchCalibrationTable(Enumerable.Range(0, 99).Select(i => 99.0 - i).ToList(), CalibrationSource.Synthetic, 1, 0, "x"));
        Assert.Throws<ArgumentException>(() => new MatchCalibrationTable([0.1], CalibrationSource.Synthetic, 1, 0, "x"));
        Assert.Throws<ArgumentException>(() => MatchCalibrationTable.Fit([(0.1, true)], CalibrationSource.Synthetic, "x"));
        var table = Table();
        Assert.Equal(0, table.Percentile(-1));
        Assert.Equal(99, table.Percentile(2));
        Assert.InRange(table.Percentile(0.5), 49, 51);
    }

    private static IReadOnlyList<CalibrationBand> Bands(params (int Items, int Positives)[] counts) =>
        counts.Select((c, i) => new CalibrationBand(50 + i * 10, 59 + i * 10, c.Items, c.Positives)).ToList();

    [Fact]
    public void A_percentage_is_production_ready_only_with_real_outcomes_enough_data_and_rising_rates()
    {
        var good = Bands((5_000, 60), (5_000, 80), (5_000, 100));
        Assert.True(Table(CalibrationSource.RealOutcomes).Assess(good).ProductionReady);

        Assert.Contains("not real user outcomes", string.Join(';', Table(CalibrationSource.Synthetic).Assess(good).Reasons));
        Assert.Contains("needs", string.Join(';', Table().Assess(Bands((500, 5), (5_000, 80))).Reasons));
        Assert.Contains("rate falls", string.Join(';', Table().Assess(Bands((5_000, 100), (5_000, 60))).Reasons));
        Assert.False(Table().Assess([]).ProductionReady);
    }
}
