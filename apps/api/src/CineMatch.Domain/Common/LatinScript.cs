namespace CineMatch.Domain.Common;

public static class LatinScript
{
    /// <summary>True when every letter is Latin (including Turkish and other extended Latin letters); digits and punctuation are ignored.</summary>
    public static bool IsLatin(string? text) =>
        text is null || text.All(c => !char.IsLetter(c) || c < '\u0250' || c is >= '\u1E00' and <= '\u1EFF');
}
