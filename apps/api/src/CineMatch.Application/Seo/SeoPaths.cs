using CineMatch.Domain.Catalog;

namespace CineMatch.Application.Seo;

/// <summary>The public URL scheme: <c>/film/{slug}-{id}</c> and <c>/dizi/{slug}-{id}</c>. <c>/movie/{id}</c> is the old form.</summary>
public static class SeoPaths
{
    public const string FilmPrefix = "film";
    public const string SeriesPrefix = "dizi";
    private const int GuidLength = 36;

    public static string Prefix(MediaType type) => type == MediaType.TvShow ? SeriesPrefix : FilmPrefix;

    /// <summary>The one canonical path of a title (lowercase id; no slug when the title has no Latin letters).</summary>
    public static string MediaPath(MediaType type, string? title, Guid id)
    {
        var slug = SeoSlug.From(title);
        return slug.Length == 0 ? $"/{Prefix(type)}/{id:D}" : $"/{Prefix(type)}/{slug}-{id:D}";
    }

    /// <summary>Reads the id from "{slug}-{id}" or a bare "{id}"; whatever the slug says is ignored.</summary>
    public static bool TryParseMediaId(string? segment, out Guid id)
    {
        id = Guid.Empty;
        if (segment is null || segment.Length < GuidLength) return false;
        if (segment.Length > GuidLength && segment[^(GuidLength + 1)] != '-') return false;
        return Guid.TryParseExact(segment.AsSpan(segment.Length - GuidLength), "D", out id);
    }
}
