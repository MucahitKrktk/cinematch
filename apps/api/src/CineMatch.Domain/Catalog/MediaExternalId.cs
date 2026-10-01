namespace CineMatch.Domain.Catalog;

/// <summary>Maps a media item to an identifier in an external provider (TMDB, IMDb, ...).</summary>
public sealed class MediaExternalId
{
    private MediaExternalId() { }

    internal MediaExternalId(Guid mediaId, string provider, string externalId)
    {
        MediaId = mediaId;
        Provider = provider;
        ExternalId = externalId;
    }

    public Guid MediaId { get; private set; }
    public string Provider { get; private set; } = null!;
    public string ExternalId { get; private set; } = null!;
}
