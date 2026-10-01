using CineMatch.Domain.Common;

namespace CineMatch.UnitTests.Domain;

public sealed class SearchTextTests
{
    [Theory]
    [InlineData("Yıldızlararası", "yildizlararasi")]
    [InlineData("YILDIZLARARASI", "yildizlararasi")]
    [InlineData("İstanbul Şeker Ğ Ü Ö Ç", "istanbul seker g u o c")]
    [InlineData("Shōgun", "shogun")]
    [InlineData("  Dune: Part Two!  ", "dune part two")]
    [InlineData("Amélie", "amelie")]
    public void Normalizes_case_turkish_characters_diacritics_and_punctuation(string input, string expected) =>
        Assert.Equal(expected, SearchText.Normalize(input));

    [Fact]
    public void Joins_several_parts_and_skips_empty_ones() =>
        Assert.Equal("interstellar yildizlararasi", SearchText.Normalize("Interstellar", null, "", "Yıldızlararası"));
}
