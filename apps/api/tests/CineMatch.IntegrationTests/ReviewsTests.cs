using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CineMatch.Domain.Interactions;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record RatedStateBody(Guid MediaId, bool IsWatched, bool InWatchlist, string Reaction, int? Rating);

public sealed record ReviewAuthorBody(Guid Id, string DisplayName);

public sealed record ReviewBody(
    Guid Id, Guid MediaId, ReviewAuthorBody Author, string Body, bool ContainsSpoilers, int? Rating, DateTime CreatedAtUtc, DateTime UpdatedAtUtc,
    bool IsEdited, bool IsMine, bool ViewerReported, bool SpoilerSuspected);

public sealed record ReviewPageBody(IReadOnlyList<ReviewBody> Items, int Page, int PageSize, int TotalCount, bool HasMore);

public sealed record CommunityBody(int RatingCount, double? Average, IReadOnlyList<int> Distribution, int ReviewCount, ReviewBody? Mine);

public sealed record MyReviewBody(Guid Id, Guid MediaId, string Title, string Type, int? Year, string? PosterSmallUrl, string Body, bool ContainsSpoilers, int? Rating, bool IsEdited);

public sealed record MyReviewPageBody(IReadOnlyList<MyReviewBody> Items, int Page, int PageSize, int TotalCount, bool HasMore);

[Collection(ApiCollection.Name)]
public sealed class ReviewsTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<(string Token, Guid Id)> MemberAsync(string name = "Yorumcu")
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/register", new { email = AuthClient.NewEmail(), displayName = name, password = "Passw0rd!" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadAsync<AuthBody>();
        return (body.AccessToken, body.User.Id);
    }

    /// <summary>Titles are shared by every test in the collection, so each test takes its own by index.</summary>
    private Task<Guid> MediaAsync(string title) => factory.WithDbAsync(db => db.Media.Where(m => m.Title == title).Select(m => m.Id).SingleAsync());

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? token = null, object? body = null) =>
        token is null
            ? (body is null ? _client.SendAsync(new HttpRequestMessage(method, url)) : _client.SendAsync(new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) }))
            : _client.SendAuthorizedAsync(method, url, token, body);

    private Task<HttpResponseMessage> RateAsync(string token, Guid mediaId, int rating) => SendAsync(HttpMethod.Put, $"/api/v1/media/{mediaId}/rating", token, new { rating });
    private Task<HttpResponseMessage> ReviewAsync(string token, Guid mediaId, string body, bool spoilers = false) =>
        SendAsync(HttpMethod.Put, $"/api/v1/media/{mediaId}/review", token, new { body, containsSpoilers = spoilers });

    private async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.Equal(expected, response.StatusCode);
        return await response.ReadAsync<T>();
    }

    private Task<int> EventsAsync(Guid userId, Guid mediaId, InteractionType type) =>
        factory.WithDbAsync(db => db.InteractionEvents.CountAsync(e => e.UserId == userId && e.MediaId == mediaId && e.Type == type));

    // ---- ratings -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Rating_a_title_marks_it_watched_leaves_the_watchlist_and_repeats_are_free()
    {
        var (token, id) = await MemberAsync();
        var media = await MediaAsync("Arrival");
        await SendAsync(HttpMethod.Post, "/api/v1/interactions", token, new { mediaId = media, action = "WatchlistAdd", source = "Detail" });

        var rated = await ReadAsync<RatedStateBody>(await RateAsync(token, media, 8));
        Assert.Equal(8, rated.Rating);
        Assert.True(rated.IsWatched);
        Assert.False(rated.InWatchlist); // the existing domain rule: watching fulfils the intent to watch
        Assert.Equal(1, await EventsAsync(id, media, InteractionType.Rated));

        await RateAsync(token, media, 8); // same value again: nothing changes
        Assert.Equal(1, await EventsAsync(id, media, InteractionType.Rated));

        Assert.Equal(5, (await ReadAsync<RatedStateBody>(await RateAsync(token, media, 5))).Rating);
        Assert.Equal(2, await EventsAsync(id, media, InteractionType.Rated));

        var detail = await (await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}", token)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(5, detail.GetProperty("userState").GetProperty("rating").GetInt32());
    }

    [Fact]
    public async Task Removing_a_rating_keeps_the_title_watched_and_is_idempotent()
    {
        var (token, id) = await MemberAsync();
        var media = await MediaAsync("Dark");
        await RateAsync(token, media, 9);

        var cleared = await ReadAsync<RatedStateBody>(await SendAsync(HttpMethod.Delete, $"/api/v1/media/{media}/rating", token));
        Assert.Null(cleared.Rating);
        Assert.True(cleared.IsWatched);
        Assert.Equal(1, await EventsAsync(id, media, InteractionType.RatingCleared));

        await SendAsync(HttpMethod.Delete, $"/api/v1/media/{media}/rating", token);
        Assert.Equal(1, await EventsAsync(id, media, InteractionType.RatingCleared));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(-3)]
    public async Task Ratings_outside_one_to_ten_are_rejected_and_change_nothing(int rating)
    {
        var (token, _) = await MemberAsync();
        var media = await MediaAsync("Se7en");

        Assert.Equal(HttpStatusCode.BadRequest, (await RateAsync(token, media, rating)).StatusCode);
        var state = await (await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}", token)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, state.GetProperty("userState").GetProperty("rating").ValueKind);
    }

    [Fact]
    public async Task Rating_needs_a_session_and_a_known_title()
    {
        var (token, _) = await MemberAsync();
        var media = await MediaAsync("Joker");

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Put, $"/api/v1/media/{media}/rating", null, new { rating = 5 })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Delete, $"/api/v1/media/{media}/rating")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await RateAsync(token, Guid.NewGuid(), 5)).StatusCode);
    }

    [Fact]
    public async Task Each_member_has_their_own_rating_and_the_community_summary_aggregates_them()
    {
        var media = await MediaAsync("Whiplash");
        var members = new[] { await MemberAsync(), await MemberAsync(), await MemberAsync() };
        var before = await ReadAsync<CommunityBody>(await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/community"));

        await RateAsync(members[0].Token, media, 10);
        await RateAsync(members[1].Token, media, 6);
        await RateAsync(members[2].Token, media, 6);
        await RateAsync(members[2].Token, media, 7); // a change replaces the member's rating, it does not add one

        var after = await ReadAsync<CommunityBody>(await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/community")); // anonymous
        Assert.Equal(before.RatingCount + 3, after.RatingCount);
        Assert.Equal(10, after.Distribution.Count);
        Assert.Equal(before.Distribution[9] + 1, after.Distribution[9]);
        Assert.Equal(before.Distribution[5] + 1, after.Distribution[5]); // the 6
        Assert.Equal(before.Distribution[6] + 1, after.Distribution[6]); // the 7
        Assert.Equal(after.RatingCount, after.Distribution.Sum());
        var expected = Math.Round((before.Average.GetValueOrDefault() * before.RatingCount + 10 + 6 + 7) / after.RatingCount, 1);
        Assert.Equal(expected, after.Average!.Value, 1);

        await SendAsync(HttpMethod.Delete, $"/api/v1/media/{media}/rating", members[0].Token);
        Assert.Equal(before.RatingCount + 2, (await ReadAsync<CommunityBody>(await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/community"))).RatingCount);
    }

    [Fact]
    public async Task The_community_summary_of_a_title_without_ratings_has_no_average()
    {
        var media = await MediaAsync("Aftersun");
        await factory.WithDbAsync(async db =>
        {
            Assert.False(await db.UserMediaInteractions.AnyAsync(i => i.MediaId == media && i.Rating != null)); // nobody else rates this title
            return 0;
        });

        var summary = await ReadAsync<CommunityBody>(await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/community"));
        Assert.Equal(0, summary.RatingCount);
        Assert.Null(summary.Average);
        Assert.All(summary.Distribution, c => Assert.Equal(0, c));
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/api/v1/media/{Guid.NewGuid()}/community")).StatusCode);
    }

    // ---- reviews -----------------------------------------------------------------------------------------

    [Fact]
    public async Task An_unmarked_spoiler_is_hidden_until_its_author_overrules_the_guess()
    {
        var (token, _) = await MemberAsync("Spoiler Yazan");
        var media = await MediaAsync("Arrival");
        const string body = "Sonunda başrol ölüyor.";

        var saved = await ReadAsync<ReviewBody>(await ReviewAsync(token, media, body, spoilers: false));
        Assert.True(saved.SpoilerSuspected);
        Assert.False(saved.ContainsSpoilers); // the author's own mark stays theirs

        var overruled = await ReadAsync<ReviewBody>(await SendAsync(HttpMethod.Put, $"/api/v1/media/{media}/review", token, new { body, containsSpoilers = false, notSpoiler = true }));
        Assert.False(overruled.SpoilerSuspected);
        Assert.False((await ReadAsync<ReviewBody>(await ReviewAsync(token, media, body, spoilers: false))).SpoilerSuspected); // same text: not judged again
        Assert.True((await ReadAsync<ReviewBody>(await ReviewAsync(token, media, body + " Finalde ihanet ediyor.", spoilers: false))).SpoilerSuspected);
    }

    [Fact]
    public async Task A_review_is_created_then_edited_in_place_one_per_member_and_title()
    {
        var (token, id) = await MemberAsync("Ayşe");
        var media = await MediaAsync("Parasite");
        await RateAsync(token, media, 9);

        var created = await ReadAsync<ReviewBody>(await ReviewAsync(token, media, "  Çok iyi bir film.  ", spoilers: true));
        Assert.Equal("Çok iyi bir film.", created.Body);
        Assert.True(created.ContainsSpoilers);
        Assert.True(created.IsMine);
        Assert.False(created.IsEdited);
        Assert.Equal(9, created.Rating); // the author's own rating travels with the review
        Assert.Equal(new ReviewAuthorBody(id, "Ayşe"), created.Author);

        factory.Clock.Shift(TimeSpan.FromMinutes(5));
        try
        {
            var edited = await ReadAsync<ReviewBody>(await ReviewAsync(token, media, "Düşününce daha da iyi.", spoilers: false));
            Assert.Equal(created.Id, edited.Id); // the same row, not a second review
            Assert.Equal("Düşününce daha da iyi.", edited.Body);
            Assert.False(edited.ContainsSpoilers);
            Assert.True(edited.IsEdited);
            Assert.Equal(created.CreatedAtUtc, edited.CreatedAtUtc);
        }
        finally
        {
            factory.Clock.Reset();
        }

        Assert.Equal(1, await factory.WithDbAsync(db => db.Reviews.CountAsync(r => r.UserId == id && r.MediaId == media)));
        var community = await ReadAsync<CommunityBody>(await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/community", token));
        Assert.Equal(created.Id, community.Mine!.Id);
    }

    [Fact]
    public async Task Invalid_reviews_are_rejected_and_writes_need_a_session_and_a_known_title()
    {
        var (token, _) = await MemberAsync();
        var media = await MediaAsync("Interstellar");

        Assert.Equal(HttpStatusCode.BadRequest, (await ReviewAsync(token, media, "")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ReviewAsync(token, media, "   \n ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ReviewAsync(token, media, new string('a', 5001))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ReviewAsync(token, media, new string('a', 5000))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReviewAsync(token, Guid.NewGuid(), "x")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Put, $"/api/v1/media/{media}/review", null, new { body = "x", containsSpoilers = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Delete, $"/api/v1/media/{media}/review")).StatusCode);
    }

    [Fact]
    public async Task A_member_can_only_ever_touch_their_own_review_of_a_title()
    {
        var alice = await MemberAsync("Alice");
        var mallory = await MemberAsync("Mallory");
        var media = await MediaAsync("La La Land");
        var aliceReview = await ReadAsync<ReviewBody>(await ReviewAsync(alice.Token, media, "Alice'in yorumu"));

        // Mallory writing "her review of this title" creates her own; Alice's is untouched.
        var malloryReview = await ReadAsync<ReviewBody>(await ReviewAsync(mallory.Token, media, "Mallory'nin yorumu"));
        Assert.NotEqual(aliceReview.Id, malloryReview.Id);
        Assert.Equal("Alice'in yorumu", await factory.WithDbAsync(db => db.Reviews.Where(r => r.Id == aliceReview.Id).Select(r => r.Body).SingleAsync()));

        // Mallory deleting "her review" removes hers only.
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, $"/api/v1/media/{media}/review", mallory.Token)).StatusCode);
        Assert.Equal(0, await factory.WithDbAsync(db => db.Reviews.CountAsync(r => r.Id == malloryReview.Id)));
        Assert.Equal(1, await factory.WithDbAsync(db => db.Reviews.CountAsync(r => r.Id == aliceReview.Id)));

        // Deleting again, or deleting where there is nothing, is a harmless no-op.
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, $"/api/v1/media/{media}/review", mallory.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/community", alice.Token)).StatusCode);
    }

    [Fact]
    public async Task Concurrent_first_writes_by_one_member_end_with_exactly_one_review()
    {
        var (token, id) = await MemberAsync();
        var media = await MediaAsync("Coherence");

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => ReviewAsync(token, media, $"Yorum {i}")));

        Assert.All(results, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict, r.StatusCode.ToString()));
        Assert.Contains(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(1, await factory.WithDbAsync(db => db.Reviews.CountAsync(r => r.UserId == id && r.MediaId == media)));
    }

    [Fact]
    public async Task Reviews_page_without_gaps_flag_spoilers_and_show_only_public_author_data()
    {
        var media = await MediaAsync("Enemy");
        var people = new List<(string Token, Guid Id)>();
        for (var i = 0; i < 5; i++)
        {
            var member = await MemberAsync($"Kişi{i}");
            people.Add(member);
            await ReviewAsync(member.Token, media, $"Yorum numara {i}", spoilers: i % 2 == 0);
            await Task.Delay(15); // distinct creation times for a stable newest-first order
        }

        var seen = new List<ReviewBody>();
        ReviewPageBody page;
        var number = 1;
        do
        {
            page = await ReadAsync<ReviewPageBody>(await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/reviews?page={number++}&pageSize=2")); // anonymous
            seen.AddRange(page.Items);
        } while (page.HasMore);

        Assert.Equal(5, page.TotalCount);
        Assert.Equal(5, seen.Count);
        Assert.Equal(5, seen.Select(r => r.Id).Distinct().Count());
        Assert.Equal(seen.OrderByDescending(r => r.CreatedAtUtc).Select(r => r.Id), seen.Select(r => r.Id)); // newest first
        Assert.Equal([true, false, true, false, true], seen.AsEnumerable().Reverse().Select(r => r.ContainsSpoilers));
        Assert.All(seen, r => Assert.False(r.IsMine)); // an anonymous viewer owns nothing

        var raw = await (await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/reviews?pageSize=50")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("@example.com", raw);
        Assert.DoesNotContain("email", raw, StringComparison.OrdinalIgnoreCase);

        var asThird = await ReadAsync<ReviewPageBody>(await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/reviews?pageSize=50", people[2].Token));
        Assert.Equal([people[2].Id], asThird.Items.Where(r => r.IsMine).Select(r => r.Author.Id));

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/reviews?pageSize=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/reviews?pageSize=51")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/reviews?page=0")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/api/v1/media/{Guid.NewGuid()}/reviews")).StatusCode);
    }

    [Fact]
    public async Task My_reviews_lists_only_the_callers_with_their_titles_and_pages()
    {
        var me = await MemberAsync();
        var other = await MemberAsync();
        var titles = new[] { "Moon", "Joker", "Se7en" };
        foreach (var title in titles)
        {
            await ReviewAsync(me.Token, await MediaAsync(title), $"{title} hakkında");
            await Task.Delay(15);
        }
        await ReviewAsync(other.Token, await MediaAsync("Moon"), "Başkasının yorumu");
        await RateAsync(me.Token, await MediaAsync("Joker"), 4);

        var first = await ReadAsync<MyReviewPageBody>(await SendAsync(HttpMethod.Get, "/api/v1/users/me/reviews?pageSize=2", me.Token));
        var second = await ReadAsync<MyReviewPageBody>(await SendAsync(HttpMethod.Get, "/api/v1/users/me/reviews?pageSize=2&page=2", me.Token));

        Assert.Equal(3, first.TotalCount);
        Assert.True(first.HasMore);
        Assert.False(second.HasMore);
        var all = first.Items.Concat(second.Items).ToList();
        Assert.Equal(titles.OrderBy(t => t), all.Select(r => r.Title).OrderBy(t => t));
        Assert.DoesNotContain(all, r => r.Body == "Başkasının yorumu");
        Assert.Equal(4, all.Single(r => r.Title == "Joker").Rating);
        Assert.Equal("Se7en", first.Items[0].Title); // most recently written first

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/api/v1/users/me/reviews")).StatusCode);
    }

    // ---- reports -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Reporting_a_review_is_recorded_once_hidden_from_nobody_and_refused_for_your_own()
    {
        var author = await MemberAsync("Yazar");
        var reader = await MemberAsync("Okuyucu");
        var media = await MediaAsync("Prisoners");
        var review = await ReadAsync<ReviewBody>(await ReviewAsync(author.Token, media, "Tartışmalı yorum"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SendAsync(HttpMethod.Post, $"/api/v1/reviews/{review.Id}/report", author.Token, new { reason = "Spam" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Post, $"/api/v1/reviews/{review.Id}/report", reader.Token, new { reason = "Spoiler", note = "  Sonu anlatıyor  " })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Post, $"/api/v1/reviews/{review.Id}/report", reader.Token, new { reason = "Abuse" })).StatusCode); // again: accepted, not duplicated

        var rows = await factory.WithDbAsync(db => db.ReviewReports.Where(r => r.ReviewId == review.Id).ToListAsync());
        var report = Assert.Single(rows);
        Assert.Equal(reader.Id, report.ReporterId);
        Assert.Equal(CineMatch.Domain.Reviews.ReportReason.Spoiler, report.Reason); // the first report stands
        Assert.Equal("Sonu anlatıyor", report.Note);

        // A report is not a verdict: the review stays visible to everyone, and the reporter sees that they reported it.
        var asReader = await ReadAsync<ReviewPageBody>(await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/reviews?pageSize=50", reader.Token));
        Assert.True(asReader.Items.Single(r => r.Id == review.Id).ViewerReported);
        var asAuthor = await ReadAsync<ReviewPageBody>(await SendAsync(HttpMethod.Get, $"/api/v1/media/{media}/reviews?pageSize=50", author.Token));
        Assert.False(asAuthor.Items.Single(r => r.Id == review.Id).ViewerReported); // the author learns nothing about reports
    }

    [Fact]
    public async Task Report_requests_are_validated_and_need_a_session_and_an_existing_review()
    {
        var reader = await MemberAsync();
        var author = await MemberAsync();
        var review = await ReadAsync<ReviewBody>(await ReviewAsync(author.Token, await MediaAsync("Incendies"), "Bir yorum"));

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Post, $"/api/v1/reviews/{review.Id}/report", null, new { reason = "Spam" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Post, $"/api/v1/reviews/{Guid.NewGuid()}/report", reader.Token, new { reason = "Spam" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, $"/api/v1/reviews/{review.Id}/report", reader.Token, new { reason = "Nonsense" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, $"/api/v1/reviews/{review.Id}/report", reader.Token, new { reason = "Other", note = new string('x', 301) })).StatusCode);
        Assert.Equal(0, await factory.WithDbAsync(db => db.ReviewReports.CountAsync(r => r.ReviewId == review.Id)));
    }

    [Fact]
    public async Task Deleting_a_review_removes_the_reports_filed_against_it()
    {
        var author = await MemberAsync();
        var reader = await MemberAsync();
        var media = await MediaAsync("Dark");
        var review = await ReadAsync<ReviewBody>(await ReviewAsync(author.Token, media, "Yorum"));
        await SendAsync(HttpMethod.Post, $"/api/v1/reviews/{review.Id}/report", reader.Token, new { reason = "Spam" });
        Assert.Equal(1, await factory.WithDbAsync(db => db.ReviewReports.CountAsync(r => r.ReviewId == review.Id)));

        await SendAsync(HttpMethod.Delete, $"/api/v1/media/{media}/review", author.Token);

        Assert.Equal(0, await factory.WithDbAsync(db => db.ReviewReports.CountAsync(r => r.ReviewId == review.Id)));
    }
}
