using CineMatch.Domain.Lists;

namespace CineMatch.Application.Abstractions.Persistence;

/// <summary>
/// Serialises writes that depend on a list's current contents (the item limit). <paramref name="work"/> runs in one
/// transaction holding the list's row lock, so concurrent adds to one list see each other's committed entries and can
/// never pass the limit together. Adds to different lists do not wait for each other.
/// </summary>
public interface IListWriteGate
{
    /// <param name="work">Receives the caller's list (tracked), or null when it does not exist or is not theirs.</param>
    Task<T> RunLockedAsync<T>(Guid userId, Guid listId, Func<UserList?, Task<T>> work, CancellationToken cancellationToken);
}
