using CineMatch.Application.Abstractions;

namespace CineMatch.Infrastructure.Observability;

/// <summary>One counter bucket per minute for the last hour, per signal. Cheap enough to record on every failure.</summary>
public sealed class OperationalSignals(TimeProvider clock) : IOperationalSignals
{
    private const int Minutes = 60;
    private readonly Dictionary<OperationalSignal, long[]> _buckets = Enum.GetValues<OperationalSignal>().ToDictionary(s => s, _ => new long[Minutes]);
    private readonly Dictionary<OperationalSignal, long> _lastMinute = Enum.GetValues<OperationalSignal>().ToDictionary(s => s, _ => 0L);
    private readonly object _gate = new();

    private long CurrentMinute => clock.GetUtcNow().ToUnixTimeSeconds() / 60;

    public void Record(OperationalSignal signal)
    {
        lock (_gate)
        {
            var minute = CurrentMinute;
            Advance(signal, minute);
            _buckets[signal][minute % Minutes]++;
        }
    }

    public int Count(OperationalSignal signal, TimeSpan window)
    {
        lock (_gate)
        {
            var minute = CurrentMinute;
            Advance(signal, minute);
            var span = (int)Math.Clamp(Math.Ceiling(window.TotalMinutes), 1, Minutes);
            var total = 0L;
            for (var i = 0; i < span; i++) total += _buckets[signal][(minute - i) % Minutes];
            return (int)Math.Min(total, int.MaxValue);
        }
    }

    /// <summary>Clears the buckets that have come around since this signal was last touched.</summary>
    private void Advance(OperationalSignal signal, long minute)
    {
        var last = _lastMinute[signal];
        if (last == 0) last = minute;
        var gap = Math.Min(minute - last, Minutes);
        for (var i = 1; i <= gap; i++) _buckets[signal][(last + i) % Minutes] = 0;
        _lastMinute[signal] = minute;
    }
}
