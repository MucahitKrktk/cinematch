using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace CineMatch.Domain.Common;

/// <summary>
/// Refuses text that members can see when it holds strong profanity or slurs (reviews, display names, lists). Deliberately
/// small and whole-word: a missed word can be reported, but a wrongly refused review cannot be explained to its author.
/// Turkish letters are kept apart ("sık sık" is an ordinary phrase), so this does not use <see cref="SearchText"/>.
/// </summary>
public static class ContentFilter
{
    public const string Message = "This text contains language that is not allowed.";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Whole words only: everyday words start the same way ("götür"), and so do names ("Amina").</summary>
    private static readonly FrozenSet<string> TurkishWords = new[]
    {
        "amk", "amq", "aq", "amına", "amcık", "amcik", "göt", "götü", "götün", "götveren", "piç", "piçi", "piçler", "piçin",
        "sik", "siki", "sikik", "sikim", "sikeyim", "sikerim", "sikiyim", "sikicem", "sikeceğim", "sikiş", "yarak", "yarrak", "yarrağı", "yarrağım",
        "ibne", "ibneler", "gavat", "puşt", "oç",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Start of a word, suffixes included.</summary>
    private static readonly string[] TurkishStems = ["orospu", "siktir", "pezeven"];

    private static readonly FrozenSet<string> EnglishWords =
        new[] { "cunt", "cunts", "nigger", "niggers", "nigga", "niggas", "faggot", "faggots" }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly string[] EnglishStems = ["fuck", "motherfuck"];

    public static bool IsAllowed(string? text) =>
        string.IsNullOrWhiteSpace(text)
        // Lower-casing "I" depends on the language ("SIK SIK" is the ordinary "sık sık"), so each list gets its own reading.
        || !(Holds(text.ToLower(Turkish), TurkishWords, TurkishStems) || Holds(text.ToLowerInvariant(), EnglishWords, EnglishStems));

    private static bool Holds(string lowered, FrozenSet<string> words, string[] stems) =>
        Tokens(lowered).Any(word => words.Contains(word) || stems.Any(s => word.StartsWith(s, StringComparison.Ordinal)));

    /// <summary>
    /// The words of the text. Look-alike digits count as letters only inside a word that has letters ("s1kt1r"), and a
    /// letter repeated three or more times counts once ("siiiktir").
    /// </summary>
    private static IEnumerable<string> Tokens(string lowered)
    {
        var word = new StringBuilder();
        foreach (var c in lowered.Normalize(NormalizationForm.FormC))
        {
            if (char.IsLetterOrDigit(c) || c is '@' or '$') { word.Append(c); continue; }
            if (word.Length > 0) yield return Clean(word);
            word.Clear();
        }
        if (word.Length > 0) yield return Clean(word);
    }

    private static string Clean(StringBuilder raw)
    {
        var hasLetter = false;
        for (var i = 0; i < raw.Length; i++) hasLetter |= char.IsLetter(raw[i]);

        var result = new StringBuilder(raw.Length);
        for (var i = 0; i < raw.Length; i++)
        {
            var c = !hasLetter ? raw[i] : raw[i] switch { '0' => 'o', '1' => 'i', '3' => 'e', '4' or '@' => 'a', '5' or '$' => 's', var other => other };
            var run = 1;
            while (i + run < raw.Length && raw[i + run] == raw[i]) run++;
            result.Append(c, run >= 3 ? 1 : run);
            i += run - 1;
        }
        return result.ToString();
    }
}
