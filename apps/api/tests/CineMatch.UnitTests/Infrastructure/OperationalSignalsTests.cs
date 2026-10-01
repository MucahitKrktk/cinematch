using CineMatch.Application.Abstractions;
using CineMatch.Infrastructure.Observability;

namespace CineMatch.UnitTests.Infrastructure;

public sealed class OperationalSignalsTests
{
    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 10, 1, 12, 0, 30, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    [Fact]
    public void Counts_fall_out_of_the_window_minute_by_minute()
    {
        var clock = new FakeClock();
        var signals = new OperationalSignals(clock);
        signals.Record(OperationalSignal.EmailFailure);
        clock.Advance(TimeSpan.FromMinutes(5));
        signals.Record(OperationalSignal.EmailFailure);
        signals.Record(OperationalSignal.EmailFailure);

        Assert.Equal(3, signals.Count(OperationalSignal.EmailFailure, TimeSpan.FromMinutes(15)));
        Assert.Equal(2, signals.Count(OperationalSignal.EmailFailure, TimeSpan.FromMinutes(5)));

        clock.Advance(TimeSpan.FromMinutes(11)); // the first is now 16 minutes old
        Assert.Equal(2, signals.Count(OperationalSignal.EmailFailure, TimeSpan.FromMinutes(15)));

        clock.Advance(TimeSpan.FromMinutes(120)); // everything has aged out, and old buckets are reused cleanly
        Assert.Equal(0, signals.Count(OperationalSignal.EmailFailure, TimeSpan.FromMinutes(60)));
        signals.Record(OperationalSignal.EmailFailure);
        Assert.Equal(1, signals.Count(OperationalSignal.EmailFailure, TimeSpan.FromMinutes(60)));
    }

    [Fact]
    public void Kinds_are_counted_separately_and_concurrent_recording_loses_nothing()
    {
        var signals = new OperationalSignals(new FakeClock());

        Parallel.For(0, 1000, _ => signals.Record(OperationalSignal.Http5xx));
        signals.Record(OperationalSignal.WorkerFailure);

        Assert.Equal(1000, signals.Count(OperationalSignal.Http5xx, TimeSpan.FromMinutes(15)));
        Assert.Equal(1, signals.Count(OperationalSignal.WorkerFailure, TimeSpan.FromMinutes(15)));
        Assert.Equal(0, signals.Count(OperationalSignal.ProviderFailure, TimeSpan.FromMinutes(15)));
    }
}
