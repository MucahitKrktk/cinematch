namespace CineMatch.Application.Abstractions;

public enum OperationalSignal
{
    /// <summary>A request that ended in a 5xx response.</summary>
    Http5xx = 1,
    /// <summary>A background worker cycle or write failed (catalog sync, impression writer, retention, health sampler).</summary>
    WorkerFailure = 2,
    /// <summary>TMDB (catalog sync, streaming availability) failed or was unreachable.</summary>
    ProviderFailure = 3,
    /// <summary>An e-mail could not be sent (or was dropped because the outbox was full).</summary>
    EmailFailure = 4,
}

/// <summary>
/// Counts things that go wrong, over a sliding window, so /health can say "Degraded" and an uptime monitor can alert on it.
/// In-memory and per instance: a monitoring aid, not a source of record (the logs are).
/// </summary>
public interface IOperationalSignals
{
    void Record(OperationalSignal signal);

    int Count(OperationalSignal signal, TimeSpan window);
}
