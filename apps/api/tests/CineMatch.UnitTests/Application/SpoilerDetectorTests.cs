using CineMatch.Application.Reviews;

namespace CineMatch.UnitTests.Application;

public class SpoilerDetectorTests
{
    private static readonly string[] Names = ["Kenan İmirzalıoğlu", "Ezel Bayraktar", "Cansu Dere", "Eyşan", "Işık Tekin"];

    [Theory]
    [InlineData("Sonunda başrol ölüyor, çok üzüldüm.")]
    [InlineData("SONUNDA ADAM ÖLÜYOR!")]
    [InlineData("Finalde kardeşine ihanet ediyor.")]
    [InlineData("Son bölümde herkes öldürülüyor.")]
    [InlineData("İkinci sezonda karısı onu terk ediyor.")]
    [InlineData("2. sezonda hapse giriyor.")]
    [InlineData("Meğer katil kardeşiymiş.")]
    [InlineData("Katil komşusu çıkıyor, hiç beklemiyordum.")]
    [InlineData("Aslında babasıymış, şok oldum.")]
    [InlineData("Meğer hepsi rüyaymış.")]
    [InlineData("Ezel ölünce diziyi bıraktım.")]
    [InlineData("Eyşan'ın ihaneti beni bitirdi.")]
    [InlineData("Işık öldürülüyor ve her şey değişiyor.")]
    [InlineData("Finaldeki twist inanılmazdı.")]
    public void Flags_sentences_that_give_the_plot_away(string body)
    {
        var verdict = SpoilerDetector.Check(body, Names);
        Assert.True(verdict.IsSuspected, body);
        Assert.False(string.IsNullOrEmpty(verdict.Clue));
    }

    [Theory]
    [InlineData("Harika bir film, herkese tavsiye ederim.")]
    [InlineData("Sonunda güzel bir yerli dizi izledim.")]
    [InlineData("Finalde ağladım.")]
    [InlineData("Final bölümü çok iyiydi.")]
    [InlineData("Meğer ne güzel filmmiş, geç kalmışım.")]
    [InlineData("Aslında fena değilmiş.")]
    [InlineData("İkinci sezonda tempo düşüyor.")]
    [InlineData("Sonunda ne olacağını söylemeyeceğim, izleyin.")]
    [InlineData("Gülmekten öldüm, aile boyu izlenir.")]
    [InlineData("Zaman öldürmek için ideal, sonunda pişman olmazsın.")]
    [InlineData("Kenan İmirzalıoğlu yine döktürmüş.")]
    [InlineData("Ezel ölümsüz bir dizi.")]
    [InlineData("Katil kim diye merak ederek izledim.")]
    [InlineData("Twist sevenlere öneririm.")]
    [InlineData("")]
    public void Leaves_ordinary_opinions_alone(string body) => Assert.False(SpoilerDetector.Check(body, Names).IsSuspected, body);

    [Fact]
    public void Clues_in_different_sentences_do_not_add_up() =>
        Assert.False(SpoilerDetector.Check("Finalde ağladım. Bir twist var ama söylemem.", Names).IsSuspected);
}
