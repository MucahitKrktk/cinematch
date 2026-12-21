using CineMatch.Domain.Common;

namespace CineMatch.UnitTests.Domain;

public sealed class ContentFilterTests
{
    [Theory]
    [InlineData("Bu film orospu çocuğunun teki")]
    [InlineData("SİKTİR git")]
    [InlineData("s1kt1r")]
    [InlineData("siiiiktir")]
    [InlineData("amk ne film")]
    [InlineData("What the FUCK")]
    [InlineData("fucking bad")]
    [InlineData("NIGGER")]
    public void Refuses_strong_profanity_and_slurs(string text) => Assert.False(ContentFilter.IsAllowed(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Sık sık izlerim, sıkıcı değil")]
    [InlineData("SIK SIK İZLERİM")]
    [InlineData("Beni alıp başka yerlere götürdü, götürür de")]
    [InlineData("Göğüs göğüse bir mücadele; sikke koleksiyonu")]
    [InlineData("Amina ve Kike")]
    [InlineData("Klasik bir film, 10/10, 1984")]
    [InlineData("Scunthorpe, Assassin, Dickens")]
    [InlineData("Piknik ve piçata")]
    public void Lets_ordinary_text_through(string? text) => Assert.True(ContentFilter.IsAllowed(text));
}
