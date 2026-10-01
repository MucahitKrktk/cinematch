using System.Net.Sockets;
using CineMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace CineMatch.UnitTests.Infrastructure;

public sealed class FailFastExecutionStrategyTests
{
    private static IExecutionStrategy CreateStrategy()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=unused", npgsql => npgsql.ExecutionStrategy(d => new FailFastExecutionStrategy(d)))
            .Options;
        return new AppDbContext(options).Database.CreateExecutionStrategy();
    }

    private static async Task<int> AttemptsUntilDoneAsync(Exception firstFailure)
    {
        var attempts = 0;
        try
        {
            await CreateStrategy().ExecuteAsync(() =>
            {
                if (++attempts == 1) throw firstFailure;
                return Task.CompletedTask;
            });
        }
        catch (Exception ex) when (ex == firstFailure) { }
        return attempts;
    }

    [Fact]
    public async Task A_dropped_connection_is_retried()
    {
        Assert.Equal(2, await AttemptsUntilDoneAsync(new NpgsqlException("Exception while reading from stream", new SocketException())));
    }

    [Fact]
    public async Task A_timeout_fails_at_once()
    {
        Assert.Equal(1, await AttemptsUntilDoneAsync(new NpgsqlException("Exception while reading from stream", new TimeoutException())));
    }
}
