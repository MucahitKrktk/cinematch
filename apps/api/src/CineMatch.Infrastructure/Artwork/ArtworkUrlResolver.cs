using CineMatch.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Artwork;

/// <summary>Stored paths are provider-relative ("/abc.jpg"); absolute URLs from other sources pass through unchanged.</summary>
public sealed class ArtworkUrlResolver(IOptions<ArtworkOptions> options) : IArtworkUrlResolver
{
    private readonly ArtworkOptions _options = options.Value;

    public string? Poster(string? path, ArtworkSize size) =>
        Build(path, size == ArtworkSize.Small ? _options.PosterSmall : _options.PosterLarge);

    public string? Backdrop(string? path, ArtworkSize size) =>
        Build(path, size == ArtworkSize.Small ? _options.BackdropSmall : _options.BackdropLarge);

    public string? Profile(string? path, ArtworkSize size) =>
        Build(path, size == ArtworkSize.Small ? _options.ProfileSmall : _options.ProfileLarge);

    public string? Logo(string? path) => Build(path, _options.Logo);

    private string? Build(string? path, string size)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (Uri.TryCreate(path, UriKind.Absolute, out var absolute) && absolute.Scheme is "http" or "https") return path;
        return $"{_options.BaseUrl.TrimEnd('/')}/{size}/{path.TrimStart('/')}";
    }
}
