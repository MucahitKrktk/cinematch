import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:cinematch_mobile/app/app_state.dart';
import 'package:cinematch_mobile/data/api.dart';
import 'package:cinematch_mobile/data/http/http_api.dart';
import 'package:cinematch_mobile/data/http/token_store.dart';
import 'package:cinematch_mobile/data/http/transport.dart';
import 'package:cinematch_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

import 'fake_server.dart';

void main() {
  late FakeServer server;
  late MemoryRefreshTokenStore store;
  late HttpApi api;

  setUp(() {
    server = FakeServer();
    store = MemoryRefreshTokenStore();
    api = HttpApi('http://localhost:5080/api/v1', tokens: store, transport: server.call);
    server.routes['POST /auth/login'] = (_) => json(auth('at-1'), setCookie: rtCookie);
  });

  group('session', () {
    test('login keeps the refresh cookie in the token store and sends the access token as a bearer only', () async {
      final user = await api.login(' deniz@ornek.com ', 'sifre-1234');
      expect(user.displayName, 'Deniz');
      expect(store.token, 'rt-1');
      expect(jsonDecode(server.requests.single.body!), {'email': 'deniz@ornek.com', 'password': 'sifre-1234'});

      server.routes['GET /profile'] = (r) => json({'unused': true});
      server.routes['GET /catalog/facets'] = (_) => json({'genres': [], 'languages': [], 'countries': []});
      await api.genreFacets();
      final call = server.to('/catalog/facets').single;
      expect(call.headers['Authorization'], 'Bearer at-1');
      expect(call.headers.containsKey('Cookie'), isFalse); // the refresh token never travels outside /auth
    });

    test('a 401 renews the access token once (with the cookie) and retries', () async {
      await api.login('deniz@ornek.com', 'sifre-1234');
      var facetsCalls = 0;
      server.routes['GET /catalog/facets'] = (r) {
        facetsCalls++;
        return r.headers['Authorization'] == 'Bearer at-2'
            ? json({'genres': [], 'languages': [], 'countries': []})
            : json({'title': 'Unauthorized'}, status: 401);
      };
      server.routes['POST /auth/refresh'] = (r) {
        expect(r.headers['Cookie'], 'cinematch_rt=rt-1');
        expect(r.headers.containsKey('Authorization'), isFalse);
        return json(auth('at-2'), setCookie: rtCookie.replaceFirst('rt-1', 'rt-2'));
      };
      await api.genreFacets();
      expect(facetsCalls, 2);
      expect(store.token, 'rt-2'); // rotated
    });

    test('concurrent 401s share one refresh', () async {
      await api.login('deniz@ornek.com', 'sifre-1234');
      server.routes['GET /catalog/facets'] = (r) =>
          r.headers['Authorization'] == 'Bearer at-2' ? json({'genres': [], 'languages': [], 'countries': []}) : json({}, status: 401);
      server.routes['POST /auth/refresh'] = (_) => json(auth('at-2'), setCookie: rtCookie);
      await Future.wait([api.genreFacets(), api.genreFacets(), api.genreFacets()]);
      expect(server.to('/auth/refresh').length, 1);
    });

    test('a refused refresh ends the session: callback once, cookie forgotten, typed error', () async {
      await api.login('deniz@ornek.com', 'sifre-1234');
      var expired = 0;
      api.onSessionExpired = () => expired++;
      server.routes['GET /catalog/facets'] = (_) => json({}, status: 401);
      server.routes['POST /auth/refresh'] = (_) => json(
        {'title': 'Unauthorized'},
        status: 401,
        setCookie: 'cinematch_rt=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/api/v1/auth',
      );
      await expectLater(api.genreFacets(), throwsA(isA<ApiException>().having((e) => e.kind, 'kind', ApiErrorKind.sessionExpired)));
      expect(expired, 1);
      expect(store.token, isNull);
    });

    test('an expired access token is renewed before the call, not after a failure', () async {
      server.routes['POST /auth/login'] = (_) =>
          json(auth('at-old', expires: DateTime.now().toUtc().subtract(const Duration(minutes: 1))), setCookie: rtCookie);
      await api.login('deniz@ornek.com', 'sifre-1234');
      server.routes['POST /auth/refresh'] = (_) => json(auth('at-new'), setCookie: rtCookie);
      server.routes['GET /catalog/facets'] = (r) => json({'genres': [], 'languages': [], 'countries': []});
      await api.genreFacets();
      expect(server.to('/catalog/facets').single.headers['Authorization'], 'Bearer at-new');
    });

    test('restoreSession uses the stored refresh token; none stored means signed out without a request', () async {
      expect(await api.restoreSession(), isNull);
      expect(server.requests, isEmpty);

      store.token = 'rt-saved';
      server.routes['POST /auth/refresh'] = (r) => json(auth('at-9'), setCookie: rtCookie);
      final user = await api.restoreSession();
      expect(user?.id, 'u1');
      expect(server.to('/auth/refresh').single.headers['Cookie'], 'cinematch_rt=rt-saved');
    });

    test('logout tells the server and forgets the session even when the server is unreachable', () async {
      await api.login('deniz@ornek.com', 'sifre-1234');
      server.down = true;
      await api.logout();
      expect(store.token, isNull);
      server.down = false;
      // Signed out is a guest: the next call goes out with no credentials at all, and a members-only answer (401)
      // reads "an account is needed", never "your session expired".
      server.routes['GET /library'] = (_) => json({'title': 'Unauthorized'}, status: 401);
      await expectLater(api.libraryCounts(), throwsA(isA<ApiException>().having((e) => e.kind, 'kind', ApiErrorKind.signInRequired)));
      final sent = server.to('/library').single;
      expect(sent.headers.keys.map((k) => k.toLowerCase()), isNot(contains('authorization')));
      expect(server.to('/auth/refresh'), isEmpty);
    });

    test('a guest reads public endpoints without a session', () async {
      server.routes['GET /media/m1/trailer'] = (_) => json({'status': 'None', 'youTubeKey': null, 'name': null, 'language': null});
      expect(await api.trailer('m1'), isNull);
      expect(server.to('/auth/refresh'), isEmpty);
    });

    test('wrong credentials and rate limits come back as their own errors', () async {
      server.routes['POST /auth/login'] = (_) => json({'title': 'Unauthorized', 'detail': 'Invalid email or password.'}, status: 401);
      await expectLater(
        api.login('a@b.co', 'x'),
        throwsA(isA<ApiException>().having((e) => e.kind, 'kind', ApiErrorKind.invalidCredentials)),
      );
      server.routes['POST /auth/login'] = (_) => const HttpResponseData(
        429,
        '{}',
        headers: {
          'retry-after': ['120'],
        },
      );
      await expectLater(
        api.login('a@b.co', 'x'),
        throwsA(
          isA<ApiException>()
              .having((e) => e.kind, 'kind', ApiErrorKind.rateLimited)
              .having((e) => e.message, 'message', contains('2 dakika')),
        ),
      );
    });
  });

  group('connection', () {
    test('trailer: only an available YouTube id is used; anything else is no trailer', () async {
      server.routes['GET /media/m1/trailer'] = (_) =>
          json({'status': 'Available', 'youTubeKey': 'vVJeYMRam0o', 'name': 'Fragman', 'language': 'tr'});
      server.routes['GET /media/m2/trailer'] = (_) => json({'status': 'None', 'youTubeKey': null, 'name': null, 'language': null});
      server.routes['GET /media/m3/trailer'] = (_) =>
          json({'status': 'Available', 'youTubeKey': 'x"><script>', 'name': null, 'language': null});

      await api.login('deniz@ornek.com', 'sifre-1234');
      final trailer = await api.trailer('m1');
      expect(trailer!.watchUri.toString(), 'https://www.youtube.com/watch?v=vVJeYMRam0o');
      expect(trailer.language, 'tr');
      expect(await api.trailer('m2'), isNull);
      expect(await api.trailer('m3'), isNull);
    });

    test('person: profile fields are read, missing ones stay empty', () async {
      server.routes['GET /people/p1'] = (_) => json({
        'id': 'p1',
        'name': 'Christopher Nolan',
        'profileUrl': 'https://image.example/p.jpg',
        'roles': ['Director', 'Writer'],
        'titleCount': 11,
        'knownFor': 'Directing',
        'biography': 'Yönetmen.',
        'biographyLanguage': 'tr',
        'birthday': '1970-07-30',
        'deathday': null,
        'placeOfBirth': 'London',
        'profileComplete': true,
      });

      await api.login('deniz@ornek.com', 'sifre-1234');
      final p = await api.person('p1');
      expect((p.name, p.titleCount), ('Christopher Nolan', 11));
      expect(p.roles, [CreditRole.director, CreditRole.writer]);
      expect((p.birthday, p.deathday, p.biographyLanguage), (DateTime(1970, 7, 30), null, 'tr'));
    });

    test('activity: feed and notifications are read; a list is shared only when asked', () async {
      final author = {'id': 'u2', 'displayName': 'Ece'};
      final title = {'id': 'm1', 'title': 'Arrival', 'type': 'Movie', 'year': 2016, 'posterSmallUrl': null};
      server.routes['GET /feed'] = (_) => json({
        'items': [
          {
            'reviewId': 'r1',
            'author': author,
            'media': title,
            'body': 'Güzel.',
            'bodyTruncated': false,
            'containsSpoilers': true,
            'rating': 9,
            'createdAtUtc': '2026-11-15T10:00:00Z',
          },
        ],
        'page': 1,
        'pageSize': 10,
        'totalCount': 1,
        'hasMore': false,
      });
      server.routes['GET /notifications'] = (_) => json({
        'items': [
          {'kind': 'FolloweeReview', 'actor': author, 'media': title, 'occurredAtUtc': '2026-11-15T10:00:00Z', 'isUnread': true},
          {'kind': 'NewFollower', 'actor': author, 'media': null, 'occurredAtUtc': '2026-11-14T10:00:00Z', 'isUnread': false},
        ],
        'unreadCount': 1,
      });
      server.routes['GET /notifications/unread-count'] = (_) => json({'unreadCount': 1});
      server.routes['POST /notifications/seen'] = (_) => const HttpResponseData(204, '');
      Map<String, Object?> list(bool isPublic) => {
        'id': 'l1',
        'name': 'Liste',
        'description': null,
        'itemCount': 0,
        'previewPosters': <String>[],
        'createdAtUtc': '2026-11-15T10:00:00Z',
        'updatedAtUtc': '2026-11-15T10:00:00Z',
        'containsMedia': null,
        'isPublic': isPublic,
      };
      server.routes['PUT /lists/l1'] = (r) => json(list((jsonDecode(r.body!) as Map)['isPublic'] == true));
      await api.login('deniz@ornek.com', 'sifre-1234');

      final item = (await api.feed()).items.single;
      expect((item.authorName, item.mediaTitle, item.rating, item.containsSpoilers), ('Ece', 'Arrival', 9, true));
      final n = await api.notifications();
      expect(n.items.map((i) => (i.kind, i.isUnread, i.mediaTitle)), [
        (NotificationKind.followeeReview, true, 'Arrival'),
        (NotificationKind.newFollower, false, null),
      ]);
      expect((n.unreadCount, await api.unreadNotifications()), (1, 1));
      await api.markNotificationsSeen();
      expect(server.to('/notifications/seen').single.method, 'POST');

      expect((await api.updateList('l1', 'Liste', null, isPublic: true)).isPublic, isTrue);
      await api.updateList('l1', 'Liste', null);
      expect((jsonDecode(server.to('/lists/l1').last.body!) as Map).containsKey('isPublic'), isFalse); // left out: visibility unchanged
    });

    test('an unreachable server is an offline error, never sample data', () async {
      server.down = true;
      await expectLater(
        api.login('a@b.co', 'sifre-1234'),
        throwsA(isA<ApiException>().having((e) => e.kind, 'kind', ApiErrorKind.offline)),
      );
      expect(api.isSample, isFalse);
    });

    test('restore while offline keeps the stored session for a retry', () async {
      store.token = 'rt-saved';
      server.down = true;
      final app = AppState(api);
      await app.restoreSession();
      expect(app.signedIn, isFalse);
      expect(app.serverUnreachable, isTrue);
      expect(store.token, 'rt-saved');

      server.down = false;
      server.routes['POST /auth/refresh'] = (_) => json(auth('at-1'), setCookie: rtCookie);
      await app.restoreSession();
      expect(app.signedIn, isTrue);
      expect(app.serverUnreachable, isFalse);
    });

    test('AppState signs the member out with a notice when the session expires mid-use', () async {
      final app = AppState(api);
      await app.login('deniz@ornek.com', 'sifre-1234');
      app.recentSearches.add('Dune');
      server.routes['GET /catalog/facets'] = (_) => json({}, status: 401);
      server.routes['POST /auth/refresh'] = (_) => json({}, status: 401);
      await expectLater(api.genreFacets(), throwsA(isA<ApiException>()));
      expect(app.signedIn, isFalse);
      expect(app.recentSearches, isEmpty);
      expect(app.sessionNotice, contains('Oturumun sona erdi'));
    });
  });

  group('catalog & search', () {
    setUp(() async {
      await api.login('deniz@ornek.com', 'sifre-1234');
      server.routes['GET /catalog/facets'] = (_) => json({
        'genres': [
          {'value': 'drama', 'label': 'Dram', 'count': 22},
          {'value': 'comedy', 'label': 'Komedi', 'count': 0},
        ],
        'languages': [],
        'countries': [],
      });
    });

    test('genre filters go out as slugs; the personal flag comes from the answer', () async {
      server.routes['GET /catalog'] = (r) => json({
        'items': [
          {'media': media('m1', 'Past Lives'), 'matchPercent': 91},
        ],
        'page': 1,
        'pageSize': 12,
        'totalCount': 22,
        'hasMore': true,
        'sort': 'Popularity',
        'personalized': false,
        'person': null,
      });
      final page = await api.catalog(const CatalogQuery(genres: {'Dram'}, sort: CatalogSort.match), pageSize: 12);
      final q = server.to('/catalog').single.uri.queryParametersAll;
      expect(q['genre'], ['drama']);
      expect(q['sort'], ['Match']);
      expect(q['pageSize'], ['12']);
      expect(page.personalized, isFalse); // e.g. a fallback to popularity: no "sana uygunluğa göre" label
      expect(page.hasMore, isTrue);
      expect(page.items.single.match.percent, 91);
      expect(page.items.single.match.reason, isNull);
    });

    test('quick search asks for the API maximum and keeps films and series', () async {
      server.routes['GET /search'] = (r) => json({
        'media': [
          {'media': media('s1', 'Dexter', type: 'TvShow'), 'matchPercent': 70},
          {'media': media('f1', 'Dexter: The Movie'), 'matchPercent': 65},
        ],
        'people': [
          {
            'id': 'p1',
            'name': 'Michael C. Hall',
            'profileUrl': null,
            'knownFor': ['Dexter'],
            'credits': 3,
          },
        ],
      });
      final r = await api.search('  dexter ');
      final q = server.to('/search').single.uri.queryParameters;
      expect(q, {'q': 'dexter', 'limit': '$searchLimit'});
      expect(r.media.map((m) => m.media.type), [MediaType.tvShow, MediaType.movie]);
      expect(r.people.single.name, 'Michael C. Hall');
    });

    test('all titles for a query come page by page from the catalogue with relevance order', () async {
      server.routes['GET /catalog'] = (r) => json({
        'items': [],
        'page': 2,
        'pageSize': 24,
        'totalCount': 30,
        'hasMore': false,
        'sort': 'Relevance',
        'personalized': false,
        'person': null,
      });
      await api.searchTitles('dark', page: 2);
      expect(server.to('/catalog').single.uri.queryParameters, {'q': 'dark', 'sort': 'Relevance', 'page': '2', 'pageSize': '24'});
    });
  });

  group('interactions & home', () {
    setUp(() => api.login('deniz@ornek.com', 'sifre-1234'));

    test('an interaction carries its source and returns the server state', () async {
      server.routes['POST /interactions'] = (r) =>
          json({'mediaId': 'm1', 'isWatched': false, 'inWatchlist': true, 'reaction': 'None', 'rating': null});
      final s = await api.interact('m1', InteractionAction.watchlistAdd, source: InteractionSource.swipe);
      expect(jsonDecode(server.to('/interactions').single.body!), {'mediaId': 'm1', 'action': 'WatchlistAdd', 'source': 'Swipe'});
      expect(s.inWatchlist, isTrue);
      expect(await api.state('m1'), isA<InteractionState>().having((x) => x.inWatchlist, 'inWatchlist', isTrue));
    });

    test('home without a connection says so, whichever request failed', () async {
      server.routes['GET /home'] = (_) => throw const SocketException('No route to host');
      server.routes['GET /library'] = (_) => throw const SocketException('No route to host');
      await expectLater(api.homeFeed(), throwsA(isA<ApiException>().having((e) => e.kind, 'kind', ApiErrorKind.offline)));
    });

    test('home combines GET /home with the first watchlist page and keeps only known collections', () async {
      server.routes['GET /home'] = (_) => json({
        'today': [media('m5', 'Heat')],
        'featured': [
          {'media': media('m1', 'Dune'), 'matchPercent': 88, 'source': 'Watchlist', 'reason': null},
          {'media': media('m4', 'Arrival'), 'matchPercent': 80, 'source': 'Taste', 'reason': null},
        ],
        'recommendations': [],
        'trending': [
          {'rank': 1, 'media': media('m2', 'Fallout', type: 'TvShow')},
        ],
        'collections': [
          {'key': 'by-mood', 'imageUrl': null},
          {'key': 'future-key', 'imageUrl': null},
        ],
        'inWatchlist': ['m5'],
      });
      server.routes['GET /library'] = (r) => json({
        'items': [
          {
            'media': media('m3', 'Severance', type: 'TvShow'),
            'state': {'mediaId': 'm3', 'isWatched': false, 'inWatchlist': true, 'reaction': 'None', 'rating': null},
            'addedAtUtc': null,
            'matchPercent': 90,
          },
        ],
        'page': 1,
        'pageSize': 12,
        'totalCount': 1,
        'hasMore': false,
        'counts': {'watchlist': 1, 'watched': 0, 'liked': 0, 'loved': 0},
      });
      final feed = await api.homeFeed();
      expect(server.to('/library').single.uri.queryParameters['view'], 'Watchlist');
      expect(feed.featured.map((p) => (p.media.title, p.source)), [('Dune', HomePickSource.watchlist), ('Arrival', HomePickSource.taste)]);
      expect(feed.today.single.title, 'Heat');
      expect(feed.listed, {'m5'});
      expect(feed.watchlist.single.title, 'Severance');
      expect(feed.collections.map((c) => (c.key, c.label)), [('moods', 'Ruh Haline Göre')]);
      expect(feed.trending.single.rank, 1);
    });
  });

  group('session robustness', () {
    const facets = {'genres': [], 'languages': [], 'countries': []};
    ApiErrorKind? kindOf(Object e) => e is ApiException ? e.kind : null;

    test('a connection drop during the refresh is an offline error: the session stays', () async {
      final app = AppState(api);
      await app.login('deniz@ornek.com', 'sifre-1234');
      server.routes['GET /catalog/facets'] = (r) => r.headers['Authorization'] == 'Bearer at-2' ? json(facets) : json({}, status: 401);
      server.routes['POST /auth/refresh'] = (_) => throw const SocketException('Network is unreachable');
      Object? error;
      try {
        await api.genreFacets();
      } catch (e) {
        error = e;
      }
      expect(kindOf(error!), ApiErrorKind.offline);
      expect(app.signedIn, isTrue);
      expect(store.token, 'rt-1');

      // The network is back: the same session renews and the call succeeds.
      server.routes['POST /auth/refresh'] = (_) => json(auth('at-2'), setCookie: rtCookie);
      await api.genreFacets();
      expect(app.signedIn, isTrue);
    });

    test('a server error during the refresh does not sign out either', () async {
      final app = AppState(api);
      await app.login('deniz@ornek.com', 'sifre-1234');
      server.routes['GET /catalog/facets'] = (_) => json({}, status: 401);
      server.routes['POST /auth/refresh'] = (_) => json({'title': 'Error'}, status: 503);
      await expectLater(api.genreFacets(), throwsA(isA<ApiException>().having((e) => e.kind, 'kind', ApiErrorKind.server)));
      expect(app.signedIn, isTrue);
      expect(store.token, 'rt-1');
    });

    test('a 401 that arrives after another call already renewed retries without a second refresh', () async {
      await api.login('deniz@ornek.com', 'sifre-1234');
      final slow = Completer<void>();
      var first = true;
      server.routes['GET /catalog/facets'] = (r) async {
        if (r.headers['Authorization'] == 'Bearer at-2') return json(facets);
        if (first) {
          first = false;
          return json({}, status: 401);
        }
        await slow.future; // this old-token answer comes back late
        return json({}, status: 401);
      };
      server.routes['POST /auth/refresh'] = (_) => json(auth('at-2'), setCookie: rtCookie);
      final late = api.genreFacets(); // sent with at-1, answered later
      await Future<void>.delayed(Duration.zero);
      await api.genreFacets(); // 401 → refresh → at-2
      slow.complete();
      await late;
      expect(server.to('/auth/refresh').length, 1);
    });

    test('switching accounts: a late refresh of the old account changes nothing for the new one', () async {
      final app = AppState(api);
      var expired = 0;
      api.onSessionExpired = () => expired++;
      await app.login('a@ornek.com', 'sifre-1234');
      final gate = Completer<void>();
      server.routes['GET /catalog/facets'] = (r) => r.headers['Authorization'] == 'Bearer at-b' ? json(facets) : json({}, status: 401);
      server.routes['POST /auth/refresh'] = (_) async {
        await gate.future;
        return json(auth('at-a2'), setCookie: rtCookie.replaceFirst('rt-1', 'rt-a2'));
      };
      final oldCall = api.genreFacets().then<Object?>((_) => null, onError: (Object e) => e);
      await Future<void>.delayed(Duration.zero);

      await app.signOut();
      server.routes['POST /auth/login'] = (_) => json({
        ...auth('at-b'),
        'user': {'id': 'u2', 'email': 'b@ornek.com', 'displayName': 'B', 'onboardingCompleted': true},
      }, setCookie: rtCookie.replaceFirst('rt-1', 'rt-b'));
      await app.login('b@ornek.com', 'sifre-1234');
      gate.complete();
      final oldError = await oldCall;

      expect(oldError, isA<ApiException>());
      expect(store.token, 'rt-b'); // the old account's rotated cookie was not stored
      expect(app.user?.id, 'u2');
      expect(expired, 0);
      await api.genreFacets(); // still the new account's token
      expect(server.to('/catalog/facets').last.headers['Authorization'], 'Bearer at-b');
    });

    test('offline mid-use leaves the member signed in', () async {
      final app = AppState(api);
      await app.login('deniz@ornek.com', 'sifre-1234');
      server.down = true;
      await expectLater(api.genreFacets(), throwsA(isA<ApiException>().having((e) => e.kind, 'kind', ApiErrorKind.offline)));
      expect(app.signedIn, isTrue);
      expect(store.token, 'rt-1');
    });
  });

  group('account, reviews and social', () {
    setUp(() => api.login('deniz@ornek.com', 'sifre-1234'));

    Map<String, Object?> review({bool mine = true}) => {
      'id': 'r1',
      'mediaId': 'm1',
      'author': {'id': 'u1', 'displayName': 'Deniz'},
      'body': 'Çok iyi.',
      'containsSpoilers': false,
      'rating': 8,
      'createdAtUtc': '2026-10-01T10:00:00Z',
      'updatedAtUtc': '2026-10-01T10:00:00Z',
      'isEdited': false,
      'isMine': mine,
      'viewerReported': false,
    };

    test('review save, its validation error in Turkish, delete and report', () async {
      server.routes['PUT /media/m1/review'] = (r) => json(review());
      final saved = await api.saveReview('m1', 'Çok iyi.', false);
      expect(jsonDecode(server.to('/media/m1/review').single.body!), {'body': 'Çok iyi.', 'containsSpoilers': false});
      expect(saved.isMine, isTrue);

      server.routes['PUT /media/m1/review'] = (r) => json({...review(), 'spoilerSuspected': true});
      expect((await api.saveReview('m1', 'Sonunda ölüyor.', false)).spoilerSuspected, isTrue);
      await api.saveReview('m1', 'Sonunda ölüyor.', false, notSpoiler: true);
      expect(jsonDecode(server.to('/media/m1/review').last.body!), containsPair('notSpoiler', true));

      server.routes['PUT /media/m1/review'] = (_) => json({
        'title': 'One or more validation errors occurred.',
        'errors': {
          'body': ['The length of Body must be 5000 characters or fewer.'],
        },
      }, status: 400);
      await expectLater(
        api.saveReview('m1', 'x' * 6000, false),
        throwsA(
          isA<ApiException>().having((e) => e.message, 'message', 'Yorum 1-5000 karakter olmalı.').having((e) => e.field, 'field', 'body'),
        ),
      );

      server.routes['DELETE /media/m1/review'] = (_) => const HttpResponseData(204, '');
      await api.deleteReview('m1');
      server.routes['POST /reviews/r9/report'] = (_) => const HttpResponseData(204, '');
      await api.reportReview('r9', 'Hakaret ya da taciz');
      await api.reportReview('r9', 'Başka bir sorun');
      expect(server.to('/reviews/r9/report').map((r) => jsonDecode(r.body!)['reason']), ['Abuse', 'Other']);
    });

    test('community carries the viewer\'s own review; reviews come one page at a time', () async {
      server.routes['GET /media/m1/community'] = (_) => json({
        'ratingCount': 3,
        'average': 7.5,
        'distribution': [0, 0, 0, 0, 0, 0, 1, 1, 1, 0],
        'reviewCount': 31,
        'mine': review(),
      });
      server.routes['GET /media/m1/reviews'] = (r) => json({
        'items': [review(mine: false)],
        'page': 2,
        'pageSize': 10,
        'totalCount': 31,
        'hasMore': true,
      });
      final c = await api.community('m1');
      expect(c.mine?.isMine, isTrue);
      final page = await api.reviews('m1', page: 2);
      expect(server.to('/media/m1/reviews').single.uri.queryParameters, {'page': '2', 'pageSize': '${PageSizes.reviews}'});
      expect((page.page, page.totalCount, page.hasMore, page.items.length), (2, 31, true, 1));
    });

    test('blocking, reporting a member and the blocked list use their endpoints', () async {
      server.routes['PUT /users/u9/block'] = (_) => const HttpResponseData(204, '');
      server.routes['DELETE /users/u9/block'] = (_) => const HttpResponseData(204, '');
      server.routes['POST /users/u9/report'] = (_) => const HttpResponseData(204, '');
      server.routes['GET /users/me/blocked'] = (_) => json([
        {'id': 'u9', 'displayName': 'Ece', 'blockedAtUtc': '2026-12-20T10:00:00Z'},
      ]);
      await api.blockUser('u9');
      expect((await api.blockedUsers()).single.displayName, 'Ece');
      await api.unblockUser('u9');
      expect(server.to('/users/u9/block').map((r) => r.method), ['PUT', 'DELETE']);
      await api.reportMember('u9', 'Spam ya da reklam');
      expect(jsonDecode(server.to('/users/u9/report').single.body!), {'reason': 'Spam'});
    });

    test('text the content filter refuses gets its own message', () async {
      server.routes['PUT /media/m1/review'] = (_) => json({
        'errors': {
          'body': ['This text contains language that is not allowed.'],
        },
      }, status: 400);
      await expectLater(
        api.saveReview('m1', 'x', false),
        throwsA(isA<ApiException>().having((e) => e.message, 'message', startsWith('Topluluk kurallarına uymayan'))),
      );
    });

    test('follow and unfollow return the server state; a public profile maps its taste', () async {
      server.routes['PUT /users/u9/follow'] = (_) => json({'userId': 'u9', 'isFollowing': true, 'followerCount': 4});
      server.routes['DELETE /users/u9/follow'] = (_) => json({'userId': 'u9', 'isFollowing': false, 'followerCount': 3});
      expect(await api.setFollow('u9', true), isTrue);
      expect(await api.setFollow('u9', false), isFalse);

      server.routes['GET /users/u9'] = (_) => json({
        'id': 'u9',
        'displayName': 'Ece',
        'followerCount': 3,
        'followingCount': 1,
        'isFollowing': false,
        'isSelf': false,
        'taste': {
          'stage': 'Forming',
          'topGenres': [
            {'slug': 'drama', 'name': 'Dram', 'share': 0.4},
          ],
          'types': {'movie': 0.7, 'tvShow': 0.3},
          'favoriteEra': '2010-2019',
        },
      });
      final p = await api.publicProfile('u9');
      expect(
        (p.displayName, p.taste?.stage, p.taste?.favoriteEra, p.taste?.topGenres.single.name),
        ('Ece', TasteStage.forming, '2010–2019', 'Dram'),
      );

      server.routes['GET /users/u8'] = (_) => json({
        'id': 'u8',
        'displayName': 'Yeni',
        'followerCount': 0,
        'followingCount': 0,
        'isFollowing': false,
        'isSelf': false,
        'taste': null,
      });
      expect((await api.publicProfile('u8')).taste, isNull);
      server.routes['GET /users/u7'] = (_) => json({'title': 'Not Found'}, status: 404);
      await expectLater(api.publicProfile('u7'), throwsA(isA<ApiException>().having((e) => e.kind, 'kind', ApiErrorKind.notFound)));
    });

    test('display name and password changes: requests, field errors and a refused session', () async {
      server.routes['PATCH /users/me'] = (r) =>
          json({'id': 'u1', 'email': 'deniz@ornek.com', 'displayName': 'Deniz K.', 'onboardingCompleted': true});
      expect((await api.updateDisplayName(' Deniz K. ')).displayName, 'Deniz K.');
      expect(jsonDecode(server.to('/users/me').single.body!), {'displayName': 'Deniz K.'});

      server.routes['PUT /auth/password'] = (r) {
        expect(r.headers['Authorization'], 'Bearer at-1');
        expect(r.headers['Cookie'], 'cinematch_rt=rt-1'); // so the API keeps this session
        return json({
          'errors': {
            'currentPassword': ['The password is incorrect.'],
          },
        }, status: 400);
      };
      await expectLater(
        api.changePassword('yanlis', 'Yeni-sifre-1'),
        throwsA(
          isA<ApiException>()
              .having((e) => e.message, 'message', 'Mevcut şifren hatalı.')
              .having((e) => e.field, 'field', 'currentPassword'),
        ),
      );
      server.routes['PUT /auth/password'] = (_) => json({
        'errors': {
          'newPassword': ['The new password must differ from the current one.'],
        },
      }, status: 400);
      await expectLater(
        api.changePassword('Eski-sifre-1', 'Eski-sifre-1'),
        throwsA(isA<ApiException>().having((e) => e.field, 'field', 'newPassword')),
      );
      server.routes['PUT /auth/password'] = (_) => const HttpResponseData(204, '');
      await api.changePassword('Eski-sifre-1', 'Yeni-sifre-1');
    });

    test('forgot password: always accepted, rate limited in Turkish, never authenticated', () async {
      server.routes['POST /auth/forgot-password'] = (_) => const HttpResponseData(202, '');
      await api.forgotPassword(' deniz@ornek.com ');
      final r = server.to('/auth/forgot-password').single;
      expect(jsonDecode(r.body!), {'email': 'deniz@ornek.com'});
      expect(r.headers.containsKey('Authorization'), isFalse);
      server.routes['POST /auth/forgot-password'] = (_) => const HttpResponseData(
        429,
        '{}',
        headers: {
          'retry-after': ['30'],
        },
      );
      await expectLater(
        api.forgotPassword('deniz@ornek.com'),
        throwsA(isA<ApiException>().having((e) => e.message, 'message', contains('30 saniye'))),
      );
    });

    test('paged endpoints ask for one page with the web page sizes', () async {
      Map<String, Object?> empty(int page) => {'items': [], 'page': page, 'pageSize': 1, 'totalCount': 0, 'hasMore': false};
      server.routes['GET /library'] = (r) => json({
        ...empty(2),
        'counts': {'watchlist': 0, 'watched': 0, 'liked': 0, 'loved': 0},
      });
      server.routes['GET /users/me/reviews'] = (_) => json(empty(1));
      server.routes['GET /users'] = (_) => json(empty(3));
      server.routes['GET /users/me/following'] = (_) => json({...empty(2), 'followerCount': 5, 'followingCount': 30});
      await api.library(LibraryView.watched, type: MediaType.tvShow, page: 2);
      await api.myReviews();
      await api.searchUsers(' ece ', page: 3);
      final f = await api.following(page: 2);
      expect(server.to('/library').single.uri.queryParameters, {'view': 'Watched', 'type': 'TvShow', 'page': '2', 'pageSize': '24'});
      expect(server.to('/users/me/reviews').single.uri.queryParameters['pageSize'], '${PageSizes.myReviews}');
      expect(server.to('/users').single.uri.queryParameters, {'q': 'ece', 'page': '3', 'pageSize': '20'});
      expect((f.followingCount, f.users.page), (30, 2)); // totals stay the server's
    });
  });
}
