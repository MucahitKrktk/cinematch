using System.Globalization;
using System.Text;

namespace CineMatch.Application.Seo;

/// <summary>
/// Lowercase ASCII slug for public URLs. Turkish letters become their plain Latin form (ç→c, ğ→g, ı→i, ö→o, ş→s, ü→u),
/// other accents are dropped, apostrophes vanish and everything else becomes a single hyphen. A title with no Latin
/// letters at all yields "" (its URL then carries the id only). The slug is cosmetic: the id decides what a URL means.
/// </summary>
public static class SeoSlug
{
    public const int MaxLength = 60;

    public static string From(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";

        var slug = new StringBuilder(MaxLength + 8);
        var pendingSeparator = false;
        foreach (var raw in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(raw) == UnicodeCategory.NonSpacingMark) continue;

            var ch = char.ToLowerInvariant(raw);
            var mapped = ch switch
            {
                'ı' => "i",
                'ß' => "ss",
                'æ' => "ae",
                'œ' => "oe",
                'ø' => "o",
                'đ' => "d",
                'ł' => "l",
                _ when char.IsAsciiLetterOrDigit(ch) => ch.ToString(),
                _ => null,
            };

            if (mapped is null)
            {
                if (!IsApostrophe(ch)) pendingSeparator = true; // "Schindler's" stays one word
                continue;
            }
            if (pendingSeparator && slug.Length > 0) slug.Append('-');
            pendingSeparator = false;
            slug.Append(mapped);
        }

        return Truncate(slug.ToString());
    }

    private static bool IsApostrophe(char ch) => ch is '\'' or '’' or '‘' or 'ʼ' or '`';

    /// <summary>Cuts at a word boundary when one is reasonably close, so a slug does not end mid-word.</summary>
    private static string Truncate(string slug)
    {
        if (slug.Length <= MaxLength) return slug;
        var cut = slug[..MaxLength];
        if (slug[MaxLength] != '-')
        {
            var boundary = cut.LastIndexOf('-');
            if (boundary >= MaxLength / 2) cut = cut[..boundary];
        }
        return cut.TrimEnd('-');
    }
}
