using System.Net;
using CineMatch.Application.Swipe;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record ReasonBody(string Kind, IReadOnlyList<string> Genres, string? SimilarTitle);

public sealed record SwipeMediaBody(Guid Id, string Title, IReadOnlyList<string> Genres);

public sealed record SwipeCardBody(SwipeMediaBody Media, string? Overview, int MatchPercent, string Confidence, ReasonBody Reason);

public sealed record SwipeRecentBody(SwipeMediaBody Media, string Type);

public sealed record SwipeProfileBody(int SignalCount, string Confidence);

public sealed record SwipeBatchBody(IReadOnlyList<SwipeCardBody> Items, bool HasMore, SwipeProfileBody Profile, IReadOnlyList<SwipeRecentBody> Recent);

public sealed record StateBody(Guid MediaId, bool IsWatched, bool InWatchlist, string Reaction);

[Collection(ApiCollection.Name)]
public sealed class SwipeTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<(string Token, Guid UserId, IReadOnlyList<Guid> Onboarded)> OnboardedUserAsync()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var catalog = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/onboarding/catalog", session.AccessToken)).ReadAsync<List<MediaBody>>();
        var picks = catalog.Take(3).Select(m => m.Id).ToList();
        await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/onboarding/complete", session.AccessToken,
            new { selections = picks.Select(id => new { mediaId = id, preference = "Like" }) });
        return (session.AccessToken, session.User.Id, picks);
    }

    private async Task<SwipeBatchBody> BatchAsync(string token, string query = "")
    {
        var response = await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/swipe" + query, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<SwipeBatchBody>();
    }

    private Task<HttpResponseMessage> InteractAsync(string token, Guid mediaId, string action, string source = "Swipe") =>
        _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", token, new { mediaId, action, source });

    private Task<Dictionary<Guid, CineMatch.Domain.Catalog.MediaType>> TypesAsync(IEnumerable<Guid> ids) =>
        factory.WithDbAsync(db => db.Media.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Type));

    [Fact]
    public async Task The_type_filter_gives_only_films_only_series_or_the_usual_mix()
    {
        var (token, _, _) = await OnboardedUserAsync();

        var mixed = await BatchAsync(token, "?limit=30");
        var films = await BatchAsync(token, "?limit=30&type=Movie");
        var series = await BatchAsync(token, "?limit=30&type=TvShow");

        var mixedTypes = (await TypesAsync(mixed.Items.Select(c => c.Media.Id))).Values.Distinct().ToList();
        Assert.Contains(CineMatch.Domain.Catalog.MediaType.Movie, mixedTypes); // no filter: films and series together, as before
        Assert.Contains(CineMatch.Domain.Catalog.MediaType.TvShow, mixedTypes);
        Assert.NotEmpty(films.Items);
        Assert.All(await TypesAsync(films.Items.Select(c => c.Media.Id)), kv => Assert.Equal(CineMatch.Domain.Catalog.MediaType.Movie, kv.Value));
        Assert.NotEmpty(series.Items);
        Assert.All(await TypesAsync(series.Items.Select(c => c.Media.Id)), kv => Assert.Equal(CineMatch.Domain.Catalog.MediaType.TvShow, kv.Value));
        Assert.Equal(mixed.Items.Count, (await BatchAsync(token, "?limit=30&type=Movie")).Items.Count + series.Items.Count); // together they are the whole feed
        Assert.False(series.HasMore); // fewer series than the batch size: nothing more to page
        Assert.True(SwipeBatchComparer.Instance.Equals(await BatchAsync(token, "?limit=30"), mixed)); // omitted type = unchanged behaviour
    }

    [Fact]
    public async Task The_type_filter_applies_before_the_popularity_cut_so_a_quiet_series_is_not_crowded_out_by_popular_films()
    {
        var (token, _, _) = await OnboardedUserAsync();
        var now = DateTime.UtcNow;
        MediaMetadata Meta(CineMatch.Domain.Catalog.MediaType type, string title, double popularity) =>
            new(type, title, title, null, "x", null, new DateOnly(2020, 1, 1), null, 100, "en", ["US"], "/p.jpg", "/b.jpg", popularity, false, null);
        var films = Enumerable.Range(0, SwipeService.PoolPerType + 20).Select(i => CineMatch.Domain.Catalog.Media.Create(Meta(CineMatch.Domain.Catalog.MediaType.Movie, $"Crowd film {i}", 1_000_000 + i), true, now)).ToList();
        var quiet = CineMatch.Domain.Catalog.Media.Create(Meta(CineMatch.Domain.Catalog.MediaType.TvShow, "Quiet series", 0.001), true, now);
        await factory.WithDbAsync(async db => { db.Media.AddRange(films); db.Media.Add(quiet); await db.SaveChangesAsync(); return 0; });
        try
        {
            // More popular films than one pool holds; a series filtered after that cut would never be offered.
            var series = await BatchAsync(token, "?limit=30&type=TvShow");
            Assert.Contains(series.Items, c => c.Media.Id == quiet.Id);
            Assert.All(await TypesAsync(series.Items.Select(c => c.Media.Id)), kv => Assert.Equal(CineMatch.Domain.Catalog.MediaType.TvShow, kv.Value));

            var movies = await BatchAsync(token, "?limit=30&type=Movie");
            Assert.DoesNotContain(movies.Items, c => c.Media.Id == quiet.Id);
            Assert.All(await TypesAsync(movies.Items.Select(c => c.Media.Id)), kv => Assert.Equal(CineMatch.Domain.Catalog.MediaType.Movie, kv.Value));
        }
        finally
        {
            var ids = films.Select(f => f.Id).Append(quiet.Id).ToList();
            await factory.WithDbAsync(async db => await db.Media.Where(m => ids.Contains(m.Id)).ExecuteDeleteAsync());
        }
    }

    /// <summary>More films than one pool holds, all of them more popular than anything in the seeded catalog.</summary>
    private async Task WithCrowdOfPopularFilmsAsync(Func<HashSet<Guid>, Task> test)
    {
        var films = Enumerable.Range(0, SwipeService.PoolPerType + 20).Select(i => CineMatch.Domain.Catalog.Media.Create(
            new MediaMetadata(CineMatch.Domain.Catalog.MediaType.Movie, $"Crowd film {i}", $"Crowd film {i}", null, "x", null, new DateOnly(2020, 1, 1), null, 100, "en", ["US"], "/p.jpg", "/b.jpg", 1_000_000 + i, false, null),
            true, DateTime.UtcNow)).ToList();
        var ids = films.Select(f => f.Id).ToHashSet();
        await factory.WithDbAsync(async db => { db.Media.AddRange(films); await db.SaveChangesAsync(); return 0; });
        try
        {
            await test(ids);
        }
        finally
        {
            await factory.WithDbAsync(async db => await db.Media.Where(m => ids.Contains(m.Id)).ExecuteDeleteAsync());
        }
    }

    [Fact]
    public async Task The_usual_mix_keeps_series_even_when_films_fill_a_whole_pool()
    {
        var (token, _, _) = await OnboardedUserAsync();
        await WithCrowdOfPopularFilmsAsync(async _ =>
        {
            var mixed = await BatchAsync(token, "?limit=30");
            Assert.Contains((await TypesAsync(mixed.Items.Select(c => c.Media.Id))).Values, t => t == CineMatch.Domain.Catalog.MediaType.TvShow);
        });
    }

    [Fact]
    public async Task Someone_who_judged_all_the_most_popular_films_is_offered_the_next_ones()
    {
        var (token, userId, _) = await OnboardedUserAsync();
        await WithCrowdOfPopularFilmsAsync(async popular =>
        {
            await factory.WithDbAsync(async db =>
            {
                foreach (var id in popular)
                {
                    var state = UserMediaInteraction.Start(userId, id);
                    state.React(Reaction.Dislike, InteractionSource.Swipe, DateTime.UtcNow);
                    db.UserMediaInteractions.Add(state);
                }
                await db.SaveChangesAsync();
                return 0;
            });

            var films = await BatchAsync(token, "?limit=30&type=Movie");

            Assert.NotEmpty(films.Items);
            Assert.DoesNotContain(films.Items, c => popular.Contains(c.Media.Id));
        });
    }

    [Fact]
    public async Task A_filtered_feed_keeps_exclusion_paging_and_every_earlier_interaction()
    {
        var (token, userId, onboarded) = await OnboardedUserAsync();
        var firstFilms = await BatchAsync(token, "?limit=10&type=Movie");
        var liked = firstFilms.Items[0].Media.Id;
        var skipped = firstFilms.Items[1].Media.Id;
        await InteractAsync(token, liked, "Like");
        await InteractAsync(token, skipped, "WatchlistAdd");
        var seriesFirst = (await BatchAsync(token, "?limit=2&type=TvShow")).Items[0].Media.Id;
        await InteractAsync(token, seriesFirst, "Dislike");

        // Switching to another type and back never resets what was judged: judged titles stay out of both feeds.
        var films = await BatchAsync(token, "?limit=30&type=Movie");
        var series = await BatchAsync(token, "?limit=30&type=TvShow");
        Assert.DoesNotContain(films.Items, c => c.Media.Id == liked || c.Media.Id == skipped || onboarded.Contains(c.Media.Id));
        Assert.DoesNotContain(series.Items, c => c.Media.Id == seriesFirst);

        // Client-side exclusion (the cards already on screen) works inside a filtered feed too, with no overlap between pages.
        var page1 = await BatchAsync(token, "?limit=5&type=Movie");
        var exclude = string.Concat(page1.Items.Select(c => $"&exclude={c.Media.Id}"));
        var page2 = await BatchAsync(token, $"?limit=5&type=Movie{exclude}");
        Assert.Equal(5, page2.Items.Count);
        Assert.Empty(page1.Items.Select(c => c.Media.Id).Intersect(page2.Items.Select(c => c.Media.Id)));

        // The earlier states are exactly as they were.
        var states = await factory.WithDbAsync(db => db.UserMediaInteractions.Where(i => i.UserId == userId).ToDictionaryAsync(i => i.MediaId));
        Assert.Equal(CineMatch.Domain.Interactions.Reaction.Like, states[liked].Reaction);
        Assert.True(states[skipped].InWatchlist);
        Assert.Equal(CineMatch.Domain.Interactions.Reaction.Dislike, states[seriesFirst].Reaction);
    }

    [Theory]
    [InlineData("?type=Anime")]
    [InlineData("?type=7")]
    [InlineData("?type=Person")]
    public async Task An_unknown_type_is_a_400(string query)
    {
        var (session, _) = await _client.RegisterSessionAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/swipe" + query, session.AccessToken)).StatusCode);
    }

    private sealed class SwipeBatchComparer : IEqualityComparer<SwipeBatchBody>
    {
        public static readonly SwipeBatchComparer Instance = new();
        public bool Equals(SwipeBatchBody? x, SwipeBatchBody? y) =>
            x is not null && y is not null && x.Items.Select(c => (c.Media.Id, c.MatchPercent)).SequenceEqual(y.Items.Select(c => (c.Media.Id, c.MatchPercent)));
        public int GetHashCode(SwipeBatchBody obj) => obj.Items.Count;
    }

    [Fact]
    public async Task Swipe_endpoints_require_authentication()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/swipe")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync("/api/v1/interactions", null)).StatusCode);
    }

    [Fact]
    public async Task Batch_excludes_evaluated_titles_is_deterministic_diverse_and_personalised()
    {
        var (token, _, onboarded) = await OnboardedUserAsync();

        var batch = await BatchAsync(token, "?limit=10");
        var again = await BatchAsync(token, "?limit=10");

        Assert.Equal(10, batch.Items.Count);
        Assert.True(batch.HasMore);
        Assert.DoesNotContain(batch.Items, c => onboarded.Contains(c.Media.Id));
        Assert.Equal(batch.Items.Select(c => (c.Media.Id, c.MatchPercent)), again.Items.Select(c => (c.Media.Id, c.MatchPercent)));
        Assert.All(batch.Items.GroupBy(c => c.Media.Genres.FirstOrDefault()), g => Assert.True(g.Count() <= 3));
        Assert.All(batch.Items, c => Assert.InRange(c.MatchPercent, 1, 99));
        Assert.Equal("Low", batch.Profile.Confidence);
        Assert.Contains(batch.Items, c => c.Reason.Kind == "TasteMatch");
        Assert.Contains(batch.Items, c => c.Reason.Kind == "Exploration");

        var excludeQuery = string.Concat(batch.Items.Select((c, i) => $"{(i == 0 ? "?" : "&")}exclude={c.Media.Id}"));
        var next = await BatchAsync(token, excludeQuery);
        Assert.Empty(next.Items.Select(c => c.Media.Id).Intersect(batch.Items.Select(c => c.Media.Id)));
    }

    [Fact]
    public async Task Like_dislike_skip_and_watchlist_persist_state_and_events_and_leave_the_feed()
    {
        var (token, userId, _) = await OnboardedUserAsync();
        var cards = (await BatchAsync(token, "?limit=4")).Items.Select(c => c.Media.Id).ToList();
        var (liked, disliked, skipped, watchlisted) = (cards[0], cards[1], cards[2], cards[3]);

        var like = await (await InteractAsync(token, liked, "Like")).ReadAsync<StateBody>();
        var likeAgain = await InteractAsync(token, liked, "Like"); // idempotent
        await InteractAsync(token, disliked, "Dislike");
        var skip = await InteractAsync(token, skipped, "Skip");
        var add = await (await InteractAsync(token, watchlisted, "WatchlistAdd")).ReadAsync<StateBody>();

        Assert.Equal("Like", like.Reaction);
        Assert.False(like.IsWatched); // liking in Swipe does not claim the user watched it
        Assert.Equal(HttpStatusCode.OK, likeAgain.StatusCode);
        Assert.Equal(HttpStatusCode.OK, skip.StatusCode);
        Assert.True(add.InWatchlist);
        Assert.Equal("None", add.Reaction); // watchlist is independent from like/dislike

        var states = await factory.WithDbAsync(db => db.UserMediaInteractions.Where(i => i.UserId == userId).ToDictionaryAsync(i => i.MediaId));
        Assert.Equal(Reaction.Like, states[liked].Reaction);
        Assert.Equal(Reaction.Dislike, states[disliked].Reaction);
        Assert.False(states.ContainsKey(skipped)); // skip is an event, not a dislike or a state row

        var events = await factory.WithDbAsync(db => db.InteractionEvents
            .Where(e => e.UserId == userId && e.Source == InteractionSource.Swipe).ToListAsync());
        Assert.Single(events, e => e.MediaId == liked && e.Type == InteractionType.Liked);
        Assert.Single(events, e => e.MediaId == disliked && e.Type == InteractionType.Disliked);
        Assert.Single(events, e => e.MediaId == skipped && e.Type == InteractionType.Skipped);
        Assert.Single(events, e => e.MediaId == watchlisted && e.Type == InteractionType.WatchlistAdded);

        var batch = await BatchAsync(token, "?limit=30");
        Assert.Empty(batch.Items.Select(c => c.Media.Id).Intersect(cards));
        Assert.Equal(new[] { watchlisted, disliked, liked }, batch.Recent.Select(r => r.Media.Id));

        var remove = await (await InteractAsync(token, watchlisted, "WatchlistRemove")).ReadAsync<StateBody>();
        Assert.False(remove.InWatchlist);
        Assert.Contains(await factory.WithDbAsync(db => db.InteractionEvents
            .Where(e => e.UserId == userId && e.MediaId == watchlisted).Select(e => e.Type).ToListAsync()), t => t == InteractionType.WatchlistRemoved);
    }

    [Fact]
    public async Task Marking_a_card_watched_puts_it_in_the_library_and_a_judged_title_is_listed_by_its_judgement()
    {
        var (token, _, _) = await OnboardedUserAsync();
        var cards = (await BatchAsync(token, "?limit=2")).Items.Select(c => c.Media.Id).ToList();

        await InteractAsync(token, cards[0], "Like");
        await InteractAsync(token, cards[0], "Watched");
        var watched = await (await InteractAsync(token, cards[1], "Watched")).ReadAsync<StateBody>();

        Assert.True(watched.IsWatched);
        Assert.Equal("None", watched.Reaction); // having seen it is not an opinion
        var batch = await BatchAsync(token, "?limit=30");
        Assert.DoesNotContain(batch.Items, c => c.Media.Id == cards[1]);
        Assert.Equal((cards[1], "Watched"), (batch.Recent[0].Media.Id, batch.Recent[0].Type));
        var onboarded = batch.Recent.Where(r => !cards.Contains(r.Media.Id)).ToList();
        Assert.All(onboarded, r => Assert.NotEqual("Watched", r.Type)); // watched and judged in one step: the judgement
    }

    [Fact]
    public async Task Invalid_interactions_are_rejected()
    {
        var (token, _, onboarded) = await OnboardedUserAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await InteractAsync(token, Guid.NewGuid(), "Like")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await InteractAsync(token, onboarded[0], "Love")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await InteractAsync(token, onboarded[0], "Like", "Onboarding")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/swipe?limit=500", token)).StatusCode);
    }
}
