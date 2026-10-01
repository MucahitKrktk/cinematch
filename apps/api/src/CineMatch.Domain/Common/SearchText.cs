using System.Globalization;
using System.Text;

namespace CineMatch.Domain.Common;

/// <summary>
/// Search normalization shared by stored text and queries: case-insensitive, Turkish-aware ("İ", "ı" → "i"),
/// diacritics folded ("ş" → "s", "ō" → "o"), punctuation collapsed to single spaces.
/// "Yıldızlararası", "YILDIZLARARASI" and "yildizlararasi" all normalize to the same text.
/// </summary>
public static class SearchText
{
    public const int MaxLength = 1000;

    public static string Normalize(params string?[] parts)
    {
        var builder = new StringBuilder();
        foreach (var part in parts)
        {
            if (string.IsNullOrWhiteSpace(part)) continue;
            var folded = part.Replace('İ', 'i').Replace('I', 'i').Replace('ı', 'i')
                .Normalize(NormalizationForm.FormD);
            foreach (var c in folded)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(c);
                if (category == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(c)) builder.Append(char.ToLowerInvariant(c));
                else if (builder.Length > 0 && builder[^1] != ' ') builder.Append(' ');
            }
            if (builder.Length > 0 && builder[^1] != ' ') builder.Append(' ');
        }

        var result = builder.ToString().Trim();
        return result.Length > MaxLength ? result[..MaxLength] : result;
    }
}
