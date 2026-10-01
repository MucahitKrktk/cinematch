namespace CineMatch.Application.Abstractions;

public enum ArtworkSize
{
    /// <summary>Cards, thumbnails, grids.</summary>
    Small = 1,
    /// <summary>Hero, swipe card, full-bleed backdrops.</summary>
    Large = 2,
}

/// <summary>Turns stored artwork paths into URLs; the only place that knows image hosts and sizes.</summary>
public interface IArtworkUrlResolver
{
    string? Poster(string? path, ArtworkSize size);
    string? Backdrop(string? path, ArtworkSize size);
    string? Profile(string? path, ArtworkSize size);
    /// <summary>Streaming-service logos are always small.</summary>
    string? Logo(string? path);
}
