using CineMatch.Domain.Common;

namespace CineMatch.Domain.Catalog;

public sealed class Person : Entity, IAuditable
{
    private Person() { }

    public const int MaxNameLength = 200;

    public string Name { get; private set; } = null!;
    public string SearchText { get; private set; } = "";
    public string? ProfileImageUrl { get; private set; }
    public string ExternalProvider { get; private set; } = null!;
    public string ExternalId { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public static Person Create(string provider, string externalId, string name, string? profileImageUrl) =>
        new()
        {
            ExternalProvider = provider,
            ExternalId = externalId,
            Name = TextLimit.Clip(name, MaxNameLength)!,
            SearchText = Common.SearchText.Normalize(name),
            ProfileImageUrl = profileImageUrl,
        };

    public void Update(string name, string? profileImageUrl)
    {
        Name = TextLimit.Clip(name, MaxNameLength)!;
        SearchText = Common.SearchText.Normalize(name);
        ProfileImageUrl = profileImageUrl;
    }
}
