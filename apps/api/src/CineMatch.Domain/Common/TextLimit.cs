namespace CineMatch.Domain.Common;

/// <summary>Keeps provider text within its column so one over-long value never fails a whole save.</summary>
public static class TextLimit
{
    /// <summary>Trims, then shortens text longer than <paramref name="max"/> to fit, ending in "…" (never splitting a surrogate pair).</summary>
    public static string? Clip(string? value, int max)
    {
        if (value is null) return null;
        var text = value.Trim();
        if (text.Length <= max) return text;
        var cut = max - 1;
        if (char.IsHighSurrogate(text[cut - 1])) cut--;
        return text[..cut].TrimEnd() + "…";
    }
}
