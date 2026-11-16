using CineMatch.Domain.Catalog;
using CineMatch.Domain.Common;

namespace CineMatch.Domain.Lists;

/// <summary>
/// A user's own collection of titles ("Hafta sonu izleyeceklerim"). Private unless its owner shares it, and independent of the
/// interaction state (watchlist, likes…): adding a title here records no taste signal.
/// </summary>
public sealed class UserList : Entity, IAuditable
{
    public const int MaxNameLength = 80;
    public const int MaxDescriptionLength = 300;
    public const int MaxItems = 500;

    private readonly List<UserListItem> _items = [];

    private UserList() { }

    public Guid UserId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }

    /// <summary>Shared by link: anyone may read it (name, description, titles, the owner's public name). Only the owner writes.</summary>
    public bool IsPublic { get; private set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>For queries only; items are written one by one (<see cref="UserListItem"/>), never loaded as a whole.</summary>
    public IReadOnlyCollection<UserListItem> Items => _items;

    public static UserList Create(Guid userId, string name, string? description)
    {
        var list = new UserList { UserId = userId };
        list.Edit(name, description);
        return list;
    }

    public void Edit(string name, string? description)
    {
        var trimmedName = name.Trim();
        if (trimmedName.Length == 0 || trimmedName.Length > MaxNameLength)
            throw new DomainException($"List name must be 1-{MaxNameLength} characters.");
        var trimmedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (trimmedDescription?.Length > MaxDescriptionLength)
            throw new DomainException($"List description must be at most {MaxDescriptionLength} characters.");
        Name = trimmedName;
        Description = trimmedDescription;
    }

    public void SetVisibility(bool isPublic) => IsPublic = isPublic;

    /// <summary>Starts an entry at the end of the list and marks the list as just changed.</summary>
    public UserListItem NewItem(Guid mediaId, int currentCount, DateTime nowUtc)
    {
        if (currentCount >= MaxItems) throw new DomainException($"A list holds at most {MaxItems} titles.");
        Touch(nowUtc);
        return new UserListItem(Id, mediaId, nowUtc);
    }

    /// <summary>Contents changed: the list sorts as recently updated (the persistence layer stamps the exact time).</summary>
    public void Touch(DateTime nowUtc) => UpdatedAtUtc = nowUtc;
}

public sealed class UserListItem
{
    private UserListItem() { }

    internal UserListItem(Guid listId, Guid mediaId, DateTime addedAtUtc)
    {
        ListId = listId;
        MediaId = mediaId;
        AddedAtUtc = addedAtUtc;
    }

    public Guid ListId { get; private set; }
    public Guid MediaId { get; private set; }
    public Media Media { get; private set; } = null!;

    /// <summary>
    /// Order key assigned by the database (an increasing sequence) when the entry is stored, so titles keep the order they
    /// were added in without reading the list first — parallel adds never compete for the same position.
    /// </summary>
    public long Position { get; private set; }

    public DateTime AddedAtUtc { get; private set; }
}
