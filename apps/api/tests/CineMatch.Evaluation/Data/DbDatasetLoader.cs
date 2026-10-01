using CineMatch.Application.Catalog;
using CineMatch.Domain.Catalog;
using Npgsql;

namespace CineMatch.Evaluation.Data;

/// <summary>
/// Reads a dataset from a PostgreSQL database in a READ ONLY transaction. Meant for a disposable copy of the real
/// database (or the synthetic perf database); it refuses the production database name so a mistyped connection string
/// cannot even read from it.
/// </summary>
public static class DbDatasetLoader
{
    public const string ProductionDatabase = "cinematch";

    public static async Task<EvalDataset> LoadAsync(string connectionString, string name, CancellationToken cancellationToken = default)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        if (string.Equals(builder.Database, ProductionDatabase, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Refusing to evaluate against '{ProductionDatabase}': use a disposable copy (see README).");

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await Execute(connection, transaction, "SET TRANSACTION READ ONLY", cancellationToken);

        var genres = await Group(connection, transaction,
            "SELECT mg.media_id, g.name FROM media_genres mg JOIN genres g ON g.id = mg.genre_id ORDER BY mg.media_id, mg.position", cancellationToken);
        var directors = await GroupIds(connection, transaction,
            "SELECT media_id, person_id FROM media_credits WHERE role IN ('Director', 'Creator') ORDER BY media_id, \"order\"", cancellationToken);
        var cast = await GroupIds(connection, transaction,
            "SELECT media_id, person_id FROM media_credits WHERE role = 'Cast' AND \"order\" < 5 ORDER BY media_id, \"order\"", cancellationToken);
        var ratings = new Dictionary<Guid, List<RatingDto>>();
        var votes = new Dictionary<(Guid, string), int>();
        await foreach (var r in Rows(connection, transaction, "SELECT media_id, source, value, vote_count FROM media_ratings", cancellationToken))
        {
            (ratings.TryGetValue(r.GetGuid(0), out var list) ? list : ratings[r.GetGuid(0)] = []).Add(new RatingDto(r.GetString(1), r.GetDecimal(2)));
            if (!r.IsDBNull(3)) votes[(r.GetGuid(0), r.GetString(1))] = r.GetInt32(3);
        }

        var catalog = new List<EvalMedia>();
        await foreach (var r in Rows(connection, transaction,
            "SELECT id, title, type, release_year, runtime_minutes, original_language, popularity, poster_path IS NOT NULL FROM media WHERE NOT is_adult", cancellationToken))
        {
            var id = r.GetGuid(0);
            var primary = MediaSummaryRow.PickPrimaryRating(ratings.GetValueOrDefault(id) ?? []);
            catalog.Add(new EvalMedia(id, r.GetString(1), Enum.Parse<MediaType>(r.GetString(2)),
                r.IsDBNull(3) ? null : r.GetInt32(3), r.IsDBNull(4) ? null : r.GetInt32(4), r.IsDBNull(5) ? null : r.GetString(5),
                r.GetDouble(6), primary?.Value,
                genres.GetValueOrDefault(id) ?? [], directors.GetValueOrDefault(id) ?? [], cast.GetValueOrDefault(id) ?? [], r.GetBoolean(7),
                primary is null ? null : votes.GetValueOrDefault((id, primary.Source)) is var v and > 0 ? v : null));
        }

        // Current state → timestamped events (the state is what V1 reads; removed states are not recoverable).
        var events = new Dictionary<Guid, List<EvalEvent>>();
        void Add(Guid user, EvalEvent e) => (events.TryGetValue(user, out var l) ? l : events[user] = []).Add(e);
        await foreach (var r in Rows(connection, transaction,
            "SELECT user_id, media_id, is_watched, watched_at_utc, in_watchlist, watchlisted_at_utc, is_favorite, favorited_at_utc, reaction, reacted_at_utc, created_at_utc FROM user_media_interactions",
            cancellationToken))
        {
            var (user, media, created) = (r.GetGuid(0), r.GetGuid(1), r.GetDateTime(10));
            DateTime At(int i) => r.IsDBNull(i) ? created : r.GetDateTime(i);
            if (r.GetBoolean(2)) Add(user, new EvalEvent(media, EvalAction.Watched, At(3)));
            if (r.GetBoolean(4)) Add(user, new EvalEvent(media, EvalAction.Watchlist, At(5)));
            var reaction = r.GetString(8);
            if (reaction == "Like") Add(user, new EvalEvent(media, EvalAction.Like, At(9)));
            if (reaction == "Dislike") Add(user, new EvalEvent(media, EvalAction.Dislike, At(9)));
            if (r.GetBoolean(6)) Add(user, new EvalEvent(media, EvalAction.Favorite, At(7)));
        }
        await foreach (var r in Rows(connection, transaction, "SELECT user_id, media_id, occurred_at_utc FROM interaction_events WHERE type = 'Skipped'", cancellationToken))
            Add(r.GetGuid(0), new EvalEvent(r.GetGuid(1), EvalAction.Skip, r.GetDateTime(2)));

        var trend = new List<Guid>();
        await foreach (var r in Rows(connection, transaction,
            "SELECT media_id FROM media_trends WHERE \"window\" = 'Week' AND scope = 'All' ORDER BY rank LIMIT 10", cancellationToken))
            trend.Add(r.GetGuid(0));

        await transaction.RollbackAsync(cancellationToken);
        var users = events.Select(kv => new EvalUser(kv.Key, "db", kv.Value.OrderBy(e => e.AtUtc).ThenBy(e => e.MediaId).ThenBy(e => e.Action).ToList()))
            .OrderBy(u => u.Id).ToList();
        return new EvalDataset(name, catalog, users, trend);
    }

    private static async Task Execute(NpgsqlConnection c, NpgsqlTransaction t, string sql, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, c, t);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async IAsyncEnumerable<NpgsqlDataReader> Rows(NpgsqlConnection c, NpgsqlTransaction t, string sql, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, c, t);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) yield return reader;
    }

    private static async Task<Dictionary<Guid, IReadOnlyList<string>>> Group(NpgsqlConnection c, NpgsqlTransaction t, string sql, CancellationToken ct)
    {
        var map = new Dictionary<Guid, List<string>>();
        await foreach (var r in Rows(c, t, sql, ct)) (map.TryGetValue(r.GetGuid(0), out var l) ? l : map[r.GetGuid(0)] = []).Add(r.GetString(1));
        return map.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<string>)kv.Value);
    }

    private static async Task<Dictionary<Guid, IReadOnlyList<Guid>>> GroupIds(NpgsqlConnection c, NpgsqlTransaction t, string sql, CancellationToken ct)
    {
        var map = new Dictionary<Guid, List<Guid>>();
        await foreach (var r in Rows(c, t, sql, ct)) (map.TryGetValue(r.GetGuid(0), out var l) ? l : map[r.GetGuid(0)] = []).Add(r.GetGuid(1));
        return map.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<Guid>)kv.Value);
    }
}
