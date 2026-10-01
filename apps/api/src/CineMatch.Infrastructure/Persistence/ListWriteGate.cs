using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Domain.Lists;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Infrastructure.Persistence;

internal sealed class ListWriteGate(AppDbContext db) : IListWriteGate
{
    public Task<T> RunLockedAsync<T>(Guid userId, Guid listId, Func<UserList?, Task<T>> work, CancellationToken cancellationToken) =>
        // A user transaction must run inside the (retrying) execution strategy; a retried attempt starts from fresh state.
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            // Row lock until commit: the next writer to this list waits here, then counts what this one committed.
            var list = (await db.UserLists
                .FromSql($"SELECT * FROM user_lists WHERE id = {listId} AND user_id = {userId} FOR UPDATE")
                .ToListAsync(cancellationToken)).SingleOrDefault();
            var result = await work(list);
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
}
