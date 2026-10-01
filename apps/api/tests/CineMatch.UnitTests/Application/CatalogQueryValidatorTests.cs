using CineMatch.Application.Browse;

namespace CineMatch.UnitTests.Application;

public sealed class CatalogQueryValidatorTests
{
    private readonly CatalogQueryValidator _validator = new(TimeProvider.System);

    [Fact]
    public void Accepts_a_combined_valid_query() =>
        Assert.True(_validator.Validate(new CatalogQuery(
            Q: "nolan", Type: CatalogTypeFilter.Movie, Genres: ["science-fiction"], YearFrom: 2010, YearTo: 2020,
            MinRating: 7.5m, RuntimeMin: 90, RuntimeMax: 180, Language: "en", Country: "US", Collection: "top-rated",
            Sort: CatalogSort.Rating, Page: 2, PageSize: 24)).IsValid);

    public static TheoryData<CatalogQuery> Invalid => new()
    {
        new CatalogQuery(YearFrom: 2020, YearTo: 2010),
        new CatalogQuery(YearFrom: 3000),
        new CatalogQuery(PageSize: 500),
        new CatalogQuery(Page: 0),
        new CatalogQuery(MinRating: 11),
        new CatalogQuery(RuntimeMin: 200, RuntimeMax: 100),
        new CatalogQuery(Genres: ["BAD!"]),
        new CatalogQuery(Mood: "sleepy"),
        new CatalogQuery(Collection: "award-winners"),
        new CatalogQuery(Language: "english"),
        new CatalogQuery(Q: new string('x', 101)),
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public void Rejects_invalid_parameters(CatalogQuery query) => Assert.False(_validator.Validate(query).IsValid);
}
