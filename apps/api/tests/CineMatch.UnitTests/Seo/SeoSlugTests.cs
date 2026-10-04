using CineMatch.Application.Seo;
using CineMatch.Domain.Catalog;

namespace CineMatch.UnitTests.Seo;

public sealed class SeoSlugTests
{
    [Theory]
    [InlineData("Interstellar", "interstellar")]
    [InlineData("Yüzüklerin Efendisi: Yüzük Kardeşliği", "yuzuklerin-efendisi-yuzuk-kardesligi")]
    [InlineData("ÇILGIN ŞEYLER ĞÖÜİ", "cilgin-seyler-goui")]
    [InlineData("ışık ıslık", "isik-islik")]
    [InlineData("İstanbul Kırmızısı", "istanbul-kirmizisi")]
    [InlineData("Amélie", "amelie")]
    [InlineData("Schindler's List", "schindlers-list")]
    [InlineData("Schindler’s List", "schindlers-list")]
    [InlineData("Fast & Furious 9", "fast-furious-9")]
    [InlineData("  --Spider-Man:   No Way Home--  ", "spider-man-no-way-home")]
    [InlineData("Straße Æon Øre Łódź", "strasse-aeon-ore-lodz")]
    [InlineData("12 Angry Men", "12-angry-men")]
    public void Titles_become_lowercase_ascii_words_joined_by_single_hyphens(string title, string expected) =>
        Assert.Equal(expected, SeoSlug.From(title));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("기생충")]
    [InlineData("!!! ???")]
    public void A_title_without_latin_letters_has_no_slug(string? title) => Assert.Equal("", SeoSlug.From(title));

    [Fact]
    public void Long_titles_are_cut_at_a_word_boundary_within_the_limit()
    {
        var slug = SeoSlug.From("Dr. Strangelove or: How I Learned to Stop Worrying and Love the Bomb and Other Long Titles");

        Assert.True(slug.Length <= SeoSlug.MaxLength);
        Assert.StartsWith("dr-strangelove-or-how-i-learned-to-stop-worrying", slug);
        Assert.False(slug.EndsWith('-'));
        Assert.DoesNotContain("--", slug);
        Assert.Equal("dr-strangelove-or-how-i-learned-to-stop-worrying-and-love", slug); // never mid-word
    }

    [Fact]
    public void A_single_endless_word_is_cut_hard()
    {
        var slug = SeoSlug.From(new string('a', 200));
        Assert.Equal(SeoSlug.MaxLength, slug.Length);
    }

    [Fact]
    public void Slugs_are_stable()
    {
        const string title = "Kuzuların Sessizliği (1991)";
        Assert.Equal(SeoSlug.From(title), SeoSlug.From(title));
    }
}

public sealed class SeoPathsTests
{
    private static readonly Guid Id = Guid.Parse("0191f0c2-7d1e-7c3a-9b6f-2a4d5e8f1b30");

    [Fact]
    public void Films_and_series_get_their_own_prefix_and_the_id_last()
    {
        Assert.Equal($"/film/yuzuklerin-efendisi-{Id}", SeoPaths.MediaPath(MediaType.Movie, "Yüzüklerin Efendisi", Id));
        Assert.Equal($"/dizi/riverdale-{Id}", SeoPaths.MediaPath(MediaType.TvShow, "Riverdale", Id));
    }

    [Fact]
    public void A_title_without_a_slug_is_addressed_by_id_alone() =>
        Assert.Equal($"/film/{Id}", SeoPaths.MediaPath(MediaType.Movie, "기생충", Id));

    [Theory]
    [InlineData("0191f0c2-7d1e-7c3a-9b6f-2a4d5e8f1b30", true)]
    [InlineData("anything-0191f0c2-7d1e-7c3a-9b6f-2a4d5e8f1b30", true)]
    [InlineData("a-b-c-0191f0c2-7d1e-7c3a-9b6f-2a4d5e8f1b30", true)]
    [InlineData("0191F0C2-7D1E-7C3A-9B6F-2A4D5E8F1B30", true)]
    [InlineData("anything0191f0c2-7d1e-7c3a-9b6f-2a4d5e8f1b30", false)] // the id must follow a hyphen
    [InlineData("0191f0c2-7d1e-7c3a-9b6f-2a4d5e8f1b3", false)]
    [InlineData("not-an-id", false)]
    [InlineData("", false)]
    [InlineData("0191f0c27d1e7c3a9b6f2a4d5e8f1b30", false)] // only the hyphenated form is a public id
    public void The_id_is_read_from_the_end_whatever_the_slug_says(string segment, bool valid)
    {
        Assert.Equal(valid, SeoPaths.TryParseMediaId(segment, out var id));
        if (valid) Assert.Equal(Id, id);
    }
}
