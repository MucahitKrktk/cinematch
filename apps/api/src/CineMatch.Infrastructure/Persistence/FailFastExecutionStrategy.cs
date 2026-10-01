using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL;

namespace CineMatch.Infrastructure.Persistence;

/// <summary>
/// Retries transient failures that fail fast (dropped connection, failover, serialization conflicts) twice with
/// short delays, but never a timeout: against a hung server each retry only adds another full timeout to the
/// user's wait without making the request succeed (measured: 39 s → 20 s for a login during a DB freeze).
/// </summary>
internal sealed class FailFastExecutionStrategy(ExecutionStrategyDependencies dependencies)
    : NpgsqlRetryingExecutionStrategy(dependencies, maxRetryCount: 2, maxRetryDelay: TimeSpan.FromSeconds(1), errorCodesToAdd: null)
{
    protected override bool ShouldRetryOn(Exception? exception) =>
        exception is not (TimeoutException or NpgsqlException { InnerException: TimeoutException }) && base.ShouldRetryOn(exception);
}
