namespace CineMatch.Infrastructure.Artwork;

/// <summary>Central image configuration. TMDB sizes: https://developer.themoviedb.org/docs/image-basics</summary>
public sealed class ArtworkOptions
{
    public const string SectionName = "Artwork";

    public string BaseUrl { get; set; } = "https://image.tmdb.org/t/p/";
    public string PosterSmall { get; set; } = "w342";
    public string PosterLarge { get; set; } = "w500";
    public string BackdropSmall { get; set; } = "w780";
    public string BackdropLarge { get; set; } = "w1280";
    public string ProfileSmall { get; set; } = "w185";
    public string ProfileLarge { get; set; } = "h632";
    public string Logo { get; set; } = "w92";
}
