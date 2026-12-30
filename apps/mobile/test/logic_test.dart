import 'package:cinematch_mobile/app/router.dart';

import 'dart:async';
import 'dart:io';

import 'package:cinematch_mobile/app/app_state.dart';
import 'package:cinematch_mobile/core/theme/typography.dart';
import 'package:cinematch_mobile/core/util/format.dart';
import 'package:cinematch_mobile/core/widgets/forms.dart';
import 'package:cinematch_mobile/data/api.dart';
import 'package:cinematch_mobile/data/models.dart';
import 'package:cinematch_mobile/data/sample/sample_api.dart';
import 'package:cinematch_mobile/features/swipe/swipe_controller.dart';
import 'package:flutter_test/flutter_test.dart';

import 'support.dart';

void main() {
  group('format (same rules as the web)', () {
    test('runtime, rating, meta, match', () {
      expect(formatRuntime(169), '2s 49dk');
      expect(formatRuntime(45), '45dk');
      expect(formatRuntime(120), '2s');
      expect(formatRuntime(null), isNull);
      expect(formatRating(8.46), '8.5');
      expect(formatMatch(96), '%96 eşleşme');
      const film = MediaSummary(id: '1', type: MediaType.movie, title: 'X', year: 2014, runtimeMinutes: 169);
      const series = MediaSummary(id: '2', type: MediaType.tvShow, title: 'Y', year: 2024);
      expect(formatMeta(film), '2014 · 2s 49dk');
      expect(formatMeta(series), '2024 · Dizi');
      expect(formatCount(12500), '12.500');
    });

    test('Turkish casing and initials', () {
      expect(trUpper('film dna · iyi'), 'FİLM DNA · İYİ');
      expect(trLower('IŞIK'), 'ışık');
      expect(initials('deniz kaya'), 'DK');
      expect(initials('ılgaz'), 'I');
    });

    test('reason sentences', () {
      const r = RecommendationReason(ReasonKind.tasteMatch, genres: ['Dram', 'Bilim Kurgu'], similarTitle: 'Arrival');
      const because = RecommendationReason(ReasonKind.becauseYouLiked, likedTitles: ['Ezel', 'Çukur']);
      expect(reasonText(because, MatchConfidence.high), 'Bunları beğendiğin için: Ezel ve Çukur.');
      expect(reasonText(r, MatchConfidence.high), 'Dram ve bilim kurgu yapımlarını seviyorsun ve Arrival gibi yapımları beğendin.');
      expect(
        reasonText(const RecommendationReason(ReasonKind.popular), MatchConfidence.low),
        endsWith('Seni tanıdıkça bu oran netleşecek.'),
      );
    });

    test('form validation', () {
      expect(validateEmail(''), isNotNull);
      expect(validateEmail('a@b'), isNotNull);
      expect(validateEmail('deniz@ornek.com'), isNull);
      expect(validateNewPassword('kisa1'), isNotNull);
      expect(validateNewPassword('sadeceharf'), isNotNull);
      expect(validateNewPassword('harf1234'), isNull);
    });
  });

  group('SampleApi', () {
    late SampleApi api;
    setUp(() async {
      api = sampleApi();
      await api.login('deniz@ornek.com', 'ornek-sifre-1');
    });

    test('loads the 30-title development catalog through the API JSON shape', () async {
      final page = await api.catalog(const CatalogQuery(), pageSize: 100);
      expect(page.totalCount, 30);
      final detail = await api.detail(await idOf(api, 'Interstellar'));
      expect(detail.summary.runtimeMinutes, 169);
      expect(detail.credits.first.name, 'Christopher Nolan');
      expect(detail.summary.backdropUrl, startsWith('https://image.tmdb.org/t/p/w1280/'));
    });

    test('a rating implies watched; unwatched clears the rating', () async {
      final id = await idOf(api, 'Dune');
      expect((await api.rate(id, 8)).isWatched, isTrue);
      final s = await api.interact(id, InteractionAction.unwatched, source: InteractionSource.detail);
      expect(s.isWatched, isFalse);
      expect(s.rating, isNull);
    });

    test('swipe never offers judged titles and respects the type filter', () async {
      final batch = await api.swipeBatch(30, const [], SwipeTypeFilter.tv);
      expect(batch.items, isNotEmpty);
      expect(batch.items.every((r) => r.media.type == MediaType.tvShow), isTrue);
      final all = await api.swipeBatch(30, const [], SwipeTypeFilter.all);
      expect(all.items.map((r) => r.media.title), isNot(contains('Interstellar'))); // seeded as watched + liked
    });

    test('list names are unique (case and Turkish letters insensitive)', () async {
      await api.createList('Yağmurlu akşamlar', null);
      expect(
        () => api.createList('YAGMURLU AKŞAMLAR', null),
        throwsA(isA<ApiException>().having((e) => e.kind, 'kind', ApiErrorKind.conflict)),
      );
      expect(() => api.createList('   ', null), throwsA(isA<ApiException>()));
    });

    test('tonight relaxes the runtime before giving up and never repeats shown titles', () async {
      const c = TonightChoices(mood: Mood.thoughtful, type: TonightType.movie, time: TonightTime.short);
      final first = await api.tonight(c, const [], 0);
      expect(first.status, TonightStatus.decided);
      final shown = [first.pick!.media.id, ...first.alternatives.map((a) => a.media.id)];
      final second = await api.tonight(c, shown, 1);
      if (second.pick != null) expect(shown, isNot(contains(second.pick!.media.id)));
    });

    test('offline simulation fails every call like a lost connection', () async {
      api.offline = true;
      expect(() => api.homeFeed(), throwsA(isA<ApiException>().having((e) => e.kind, 'kind', ApiErrorKind.offline)));
    });
  });

  group('search', () {
    final api = sampleApi();

    test('normalisation ignores case, accents, punctuation and spacing', () {
      expect(SampleApi.normalize('Spider-Man: No  Way Home'), 'spider man no way home');
      expect(SampleApi.normalize('İSTANBUL Şōgun'), 'istanbul sogun');
      expect(SampleApi.textMatches('Blade Runner 2049', '  blade   RUNNER '), isTrue);
      expect(SampleApi.textMatches('Blade Runner 2049', 'bladerunner'), isTrue);
      expect(SampleApi.textMatches('Shōgun', 'shogun'), isTrue);
      expect(SampleApi.textMatches('Dune', 'dexter'), isFalse);
    });

    test('films and series are both searched', () async {
      final series = await api.search('severance');
      expect(series.media.map((r) => r.media.type), contains(MediaType.tvShow));
      final film = await api.search('BLADE-runner');
      expect(film.media.map((r) => r.media.title), contains('Blade Runner 2049'));
      expect(film.media.map((r) => r.media.type), contains(MediaType.movie));
    });

    test('a title missing from the catalogue returns nothing (no invented results)', () async {
      final r = await api.search('Dexter');
      expect(r.media, isEmpty);
      final all = await api.catalog(const CatalogQuery(), pageSize: 100);
      expect(all.items.where((x) => SampleApi.textMatches(x.media.title, 'dexter')), isEmpty);
    });
  });

  group('genre facets', () {
    final api = sampleApi();

    test('every genre with titles is counted once and a page is capped', () async {
      final facets = await api.genreFacets();
      expect(facets, isNotEmpty);
      expect(facets.map((f) => f.genre).toSet().length, facets.length);
      final top = facets.first;
      final page = await api.catalog(CatalogQuery(genres: {top.genre}, sort: CatalogSort.match), pageSize: 3);
      expect(page.items.length, lessThanOrEqualTo(3));
      expect(page.totalCount, top.count);
      expect(page.items.every((r) => r.media.genres.contains(top.genre)), isTrue);
    });
  });

  group('SwipeController', () {
    test('decide, undo, summary after N decisions', () async {
      final app = await signedInState();
      final deck = SwipeController(app, summaryEvery: 3);
      await deck.start();
      final first = deck.top!;
      await deck.decide(SwipeDecision.liked);
      expect(app.stateOf(first.media.id).reaction, Reaction.like);
      expect(deck.top!.media.id, isNot(first.media.id));

      await deck.undo();
      expect(deck.top!.media.id, first.media.id);
      expect(app.stateOf(first.media.id).reaction, Reaction.none);
      expect(deck.history, isEmpty);

      await deck.decide(SwipeDecision.watched);
      expect(app.stateOf(first.media.id).isWatched, isTrue);
      await deck.toggleLoved();
      expect(deck.last!.loved, isTrue);
      expect(app.stateOf(first.media.id).reaction, Reaction.like);
      await deck.undo();
      expect(app.stateOf(first.media.id).isWatched, isFalse);
      expect(app.stateOf(first.media.id).reaction, Reaction.none);
      await deck.decide(SwipeDecision.watchlistAdded);
      expect(app.stateOf(first.media.id).inWatchlist, isTrue);
      await deck.decide(SwipeDecision.disliked);
      await deck.decide(SwipeDecision.liked);
      expect(deck.showSummary, isTrue);
      expect(deck.count(SwipeDecision.liked), 1);
      expect(deck.bestLikes.single.media.id, deck.history.last.item.media.id);
      final judged = deck.history.map((h) => h.item.media.id).toSet();
      final next = await deck.suggestions();
      expect(next, hasLength(3));
      expect(next.map((i) => i.media.id).toSet().intersection(judged), isEmpty);
      deck.continueAfterSummary();
      expect(deck.showSummary, isFalse);
    });

    test('a late answer for the previous type never reaches the new deck', () async {
      final slow = _GatedApi();
      final app = AppState(slow);
      await app.login('deniz@ornek.com', 'ornek-sifre-1');
      final deck = SwipeController(app);

      slow.gate = Completer<void>();
      final allRequest = deck.start(); // "Karışık" request held back
      final gate = slow.gate!;
      slow.gate = null;
      await deck.setType(SwipeTypeFilter.tv); // "Dizi" answers first
      gate.complete();
      await allRequest;

      expect(deck.deck, isNotEmpty);
      expect(deck.deck.every((r) => r.media.type == MediaType.tvShow), isTrue);
    });

    test('a failed save puts the card back', () async {
      final api = sampleApi();
      final app = AppState(api);
      await app.login('deniz@ornek.com', 'ornek-sifre-1');
      final deck = SwipeController(app);
      await deck.start();
      final top = deck.top!;
      api.offline = true;
      await expectLater(deck.decide(SwipeDecision.liked), throwsA(isA<ApiException>()));
      expect(deck.top!.media.id, top.media.id);
      expect(deck.history, isEmpty);
    });
  });

  test('reset link token is read from the fragment or the query', () {
    expect(resetTokenFrom(Uri.parse('https://cinematch.example/reset-password#token=abc123')), 'abc123');
    expect(resetTokenFrom(Uri.parse('/reset-password?token=q1')), 'q1');
    expect(resetTokenFrom(Uri.parse('/reset-password')), isNull);
    expect(resetTokenFrom(Uri.parse('/reset-password#token=')), isNull);
  });

  test('life line counts whole years for the living and the dead', () {
    final now = DateTime(2026, 11, 15);
    expect(lifeLine(DateTime(1963, 12, 18), null, now: now), '18 Aralık 1963 (62 yaşında)');
    expect(lifeLine(DateTime(1946, 2, 21), DateTime(2016, 1, 14), now: now), '21 Şubat 1946 – 14 Ocak 2016 (69 yaşında öldü)');
    expect(lifeLine(null, null, now: now), isNull);
  });

  test('only YouTube ids become a trailer link', () {
    expect(Trailer.isValidKey('vVJeYMRam0o'), isTrue);
    expect(Trailer.isValidKey('x y"><script>'), isFalse);
    expect(Trailer.isValidKey(null), isFalse);
    expect(const Trailer('vVJeYMRam0o').watchUri.toString(), 'https://www.youtube.com/watch?v=vVJeYMRam0o');
  });
}

/// Holds swipe answers behind a gate to reproduce out-of-order responses.
class _GatedApi extends SampleApi {
  _GatedApi() : super(latency: Duration.zero, loadCatalog: () => File('assets/sample/catalog.json').readAsString());
  Completer<void>? gate;

  @override
  Future<SwipeBatch> swipeBatch(int limit, List<String> exclude, SwipeTypeFilter type) async {
    final g = gate;
    final result = await super.swipeBatch(limit, exclude, type);
    if (g != null) await g.future;
    return result;
  }
}
