using System.Text.RegularExpressions;

namespace CineMatch.Application.Reviews;

/// <param name="Score">Strength of the strongest sentence; <see cref="SpoilerDetector.Threshold"/> and up is suspected.</param>
/// <param name="Clue">The sentence that gave it away; null when nothing was found.</param>
public sealed record SpoilerVerdict(int Score, string? Clue)
{
    public bool IsSuspected => Score >= SpoilerDetector.Threshold;
}

/// <summary>
/// Rule-based guess whether an unmarked Turkish review gives the plot away. One clue alone ("finalde", "meğer", "twist")
/// is how people talk about any film; a sentence is suspected when two meet: a place in the story, a reveal word or
/// someone's name, together with what happens to them. Pure and deterministic; the author can overrule it.
/// </summary>
public static partial class SpoilerDetector
{
    public const int Threshold = 2;
    private const int MinNameLength = 3;

    /// <param name="names">Names of the title's cast and characters.</param>
    public static SpoilerVerdict Check(string body, IReadOnlyCollection<string> names)
    {
        var people = names
            .SelectMany(n => Word().Matches(Lower(n)).Select(m => m.Value))
            .Where(n => n.Length >= MinNameLength)
            .ToHashSet(StringComparer.Ordinal);

        var best = new SpoilerVerdict(0, null);
        foreach (var sentence in SentenceEnd().Split(body))
        {
            var score = Score(Idiom().Replace(Lower(sentence), " "), people);
            if (score > best.Score) best = new SpoilerVerdict(score, sentence.Trim());
        }
        return best;
    }

    private static int Score(string sentence, HashSet<string> people)
    {
        var score = 0;
        if (Ending().IsMatch(sentence)) score++;
        if (Reveal().IsMatch(sentence)) score++;
        if (Fate().IsMatch(sentence)) score++;
        if (Identity().IsMatch(sentence)) score++;
        if (Culprit().IsMatch(sentence)) score += Threshold;
        // A name only says who; it counts once something happens to them.
        if (score > 0 && Fate().IsMatch(sentence) && (Role().IsMatch(sentence) || Word().Matches(sentence).Any(w => people.Contains(w.Value)))) score++;
        return score;
    }

    /// <summary>Turkish casing whatever the server's culture: "I" is "ı" and "İ" is "i".</summary>
    private static string Lower(string text) => text.Replace('İ', 'i').Replace('I', 'ı').ToLowerInvariant();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();

    /// <summary>A period after a digit is an ordinal ("2. sezonda"), not the end of a sentence.</summary>
    [GeneratedRegex(@"(?<!\d)\.|[!?…;\n]")]
    private static partial Regex SentenceEnd();

    /// <summary>Sayings that use the same verbs without telling anything.</summary>
    [GeneratedRegex(@"\b(gülmekten|meraktan|sıkıntıdan|heyecandan|korkudan|zaman)\s+öl\w*|\b(beni|bizi)\s+öldür\w*")]
    private static partial Regex Idiom();

    [GeneratedRegex(@"\b(en )?sonunda\b|\bfinal(de|deki|inde|indeki)\b|\bson (bölüm|sahne|sezon|dakika)\w*|\b(birinci|ikinci|üçüncü|dördüncü|beşinci|\d+\.) sezon(da|un|daki)\b")]
    private static partial Regex Ending();

    [GeneratedRegex(@"\bmeğer(se)?\b|\baslında\b|\btwist\w*|\bters köşe\w*|\bortaya çık\w*")]
    private static partial Regex Reveal();

    /// <summary>What happens to someone: death, betrayal, prison, leaving.</summary>
    [GeneratedRegex(@"\böl(üyor|ür|dü|müş|ünce|mesi|ecek|üm(ü|üne|ünden))\w*|\böldür(ül)?(üyor|ür|dü|müş|ünce|mesi|ecek)\w*|\bintihar\b|\bihanet\w*|\bhapse (gir|düş)\w*|\bterk (ed|et)\w*|\bşehit (ol|düş)\w*|\bvurul(uyor|du|up|ması|unca)\w*|\bevlen(iyor|di|ip)\w*|\bkavuş(uyor|tu|ama)\w*")]
    private static partial Regex Fate();

    /// <summary>Someone or something turns out to be something else: "babasıymış", "rüyaymış", "ajan çıkıyor".</summary>
    [GeneratedRegex(@"\b(baba|anne|kardeş|abi|abla|oğl|oğul|kız|eş|ikiz|ajan|polis|hain|ölü|hayalet|rüya|katil|suçlu|sahte|komşu|patron)\p{L}*(ymış|ymiş|ymuş|ymüş|mış|miş|muş|müş)\b|\b(baba|anne|kardeş|abi|abla|oğl|oğul|kız|ikiz|ajan|polis|hain|ölü|hayalet|rüya|katil|suçlu|sahte|komşu|patron)\p{L}* çık(ıyor|tı|ar|ması|ınca)\w*")]
    private static partial Regex Identity();

    /// <summary>Naming the killer is a spoiler by itself.</summary>
    [GeneratedRegex(@"\bkatil(i|in)?\b(?!\s+kim).*\b(çık(ıyor|tı|ar|ması|ınca)|\p{L}+(ymış|ymiş|ymuş|ymüş))\b")]
    private static partial Regex Culprit();

    [GeneratedRegex(@"\b(başrol|karakter|kahraman|herkes|adam|kadın|baba|anne|kardeş|karı|koca|sevgili|çocuk|kız|oğl)\p{L}*\b")]
    private static partial Regex Role();
}
