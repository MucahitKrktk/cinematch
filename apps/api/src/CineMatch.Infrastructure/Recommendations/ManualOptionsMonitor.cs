using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>
/// An <see cref="IOptionsMonitor{TOptions}"/> whose value is set by code (and notifies listeners): for hosts and tests that construct the
/// measurement services directly and want to flip a flag at runtime the way a configuration reload does.
/// </summary>
public sealed class ManualOptionsMonitor<T>(T initial) : IOptionsMonitor<T>
{
    private readonly List<Action<T, string?>> _listeners = [];

    public T CurrentValue { get; private set; } = initial;

    public T Get(string? name) => CurrentValue;

    public void Set(T value)
    {
        CurrentValue = value;
        Action<T, string?>[] listeners;
        lock (_listeners) listeners = [.. _listeners];
        foreach (var listener in listeners) listener(value, null);
    }

    public IDisposable OnChange(Action<T, string?> listener)
    {
        lock (_listeners) _listeners.Add(listener);
        return new Subscription(() => { lock (_listeners) _listeners.Remove(listener); });
    }

    private sealed class Subscription(Action dispose) : IDisposable
    {
        public void Dispose() => dispose();
    }
}
