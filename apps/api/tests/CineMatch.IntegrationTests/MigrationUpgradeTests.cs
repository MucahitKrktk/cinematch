using CineMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;

namespace CineMatch.IntegrationTests;

/// <summary>
/// The two ways a release meets a database: a brand-new one, and one that holds the previous release's data. Both must reach
/// the latest schema without losing anything. (Own disposable container: it must start from a specific old schema.)
/// </summary>
public sealed class MigrationUpgradeTests : IAsyncLifetime
{
    /// <summary>The newest migration before account management (Phase 14) — what a database from the previous release looks like.</summary>
    private const string PreviousRelease = "20260930083620_AddShadowValidation";

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public Task InitializeAsync() => _database.StartAsync();

    public Task DisposeAsync() => _database.DisposeAsync().AsTask();

    private AppDbContext Context() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql(_database.GetConnectionString())
        .UseSnakeCaseNamingConvention()
        .Options);

    private async Task<long> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_database.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_database.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task A_database_from_the_previous_release_upgrades_in_place_and_keeps_its_data()
    {
        await using (var old = Context())
            await old.GetService<IMigrator>().MigrateAsync(PreviousRelease);

        Assert.Equal(0, await ScalarAsync("select count(*) from information_schema.tables where table_name in ('password_reset_tokens','review_reports')"));
        var userId = Guid.NewGuid();
        await ExecuteAsync($"""
            insert into users (id, email, display_name, search_text, password_hash, created_at_utc, updated_at_utc)
            values ('{userId}', 'old@example.com', 'Eski Üye', 'eski uye', 'hash', now(), now());
            insert into refresh_tokens (id, user_id, token_hash, created_at_utc, expires_at_utc)
            values ('{Guid.NewGuid()}', '{userId}', 'abc', now(), now() + interval '30 days');
            insert into user_lists (id, user_id, name, created_at_utc, updated_at_utc)
            values ('{Guid.NewGuid()}', '{userId}', 'Eski liste', now(), now());
            """);

        await using (var upgrade = Context())
        {
            await upgrade.Database.MigrateAsync(); // what ApplyMigrationsOnStartup / a deploy step does
            Assert.Empty(await upgrade.Database.GetPendingMigrationsAsync());
        }

        Assert.Equal(1, await ScalarAsync($"select count(*) from users where id = '{userId}' and display_name = 'Eski Üye'"));
        Assert.Equal(1, await ScalarAsync($"select count(*) from refresh_tokens where user_id = '{userId}'"));
        Assert.Equal(1, await ScalarAsync($"select count(*) from user_lists where user_id = '{userId}'"));
        Assert.Equal(2, await ScalarAsync("select count(*) from information_schema.tables where table_name in ('password_reset_tokens','review_reports')"));

        // The old member can use the new tables straight away, and deleting them still cascades everything.
        await ExecuteAsync($"insert into password_reset_tokens (id, user_id, token_hash, created_at_utc, expires_at_utc) values ('{Guid.NewGuid()}', '{userId}', 'h', now(), now() + interval '1 hour')");
        await ExecuteAsync($"delete from users where id = '{userId}'");
        Assert.Equal(0, await ScalarAsync("select count(*) from password_reset_tokens"));
        Assert.Equal(0, await ScalarAsync("select count(*) from refresh_tokens"));
    }

    [Fact]
    public async Task An_empty_database_reaches_the_latest_schema_and_migrating_again_is_a_no_op()
    {
        await using (var first = Context()) await first.Database.MigrateAsync();
        var history = await ScalarAsync("select count(*) from \"__EFMigrationsHistory\"");

        await using (var again = Context())
        {
            Assert.Empty(await again.Database.GetPendingMigrationsAsync());
            await again.Database.MigrateAsync();
        }

        Assert.Equal(history, await ScalarAsync("select count(*) from \"__EFMigrationsHistory\""));
        Assert.True(history > 10);
        // The pieces every release depends on exist: trigram search, row versions, the cascade the account deletion relies on.
        Assert.Equal(1, await ScalarAsync("select count(*) from pg_extension where extname = 'pg_trgm'"));
        Assert.True(await ScalarAsync("select count(*) from information_schema.table_constraints where constraint_type = 'FOREIGN KEY' and table_name in ('refresh_tokens','user_media_interactions','reviews','review_reports','user_follows','user_lists','password_reset_tokens')") >= 8);
        Assert.Equal(0, await ScalarAsync("select count(*) from pg_constraint c join pg_class t on t.oid = c.conrelid where c.contype = 'f' and c.confrelid = 'users'::regclass and c.confdeltype <> 'c'")); // every FK to users cascades
    }
}
