using CineMatch.Domain.Common;

namespace CineMatch.Domain.Catalog;

/// <summary>Canonical genre. Providers map their own genre ids onto <see cref="Slug"/>.</summary>
public sealed class Genre : Entity
{
    private Genre() { }

    public string Slug { get; private set; } = null!;
    public string Name { get; private set; } = null!;

    public static Genre Create(string slug, string name) =>
        new() { Slug = slug.Trim().ToLowerInvariant(), Name = name.Trim() };

    public void Rename(string name) => Name = name.Trim();
}
