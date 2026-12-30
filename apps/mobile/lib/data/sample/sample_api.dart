import 'dart:convert';
import 'dart:math' as math;

import 'package:flutter/services.dart' show rootBundle;

import '../api.dart';
import '../models.dart';
import 'sample_people.dart';

/// On-device implementation of [CineMatchApi] for the prototype.
///
/// The catalog is the API's 30-title development catalog (assets/sample/catalog.json, same JSON shape as
/// GET /media/{id}). Everything the user does lives in memory on this device only. Matching, Tonight and Film DNA use
/// simple, transparent heuristics in the spirit of the server (taste genres from likes) — not the real engine.
class SampleApi implements CineMatchApi {
  SampleApi({this.latency = const Duration(milliseconds: 320), Future<String> Function()? loadCatalog})
    : _loadCatalog = loadCatalog ?? (() => rootBundle.loadString('assets/sample/catalog.json'));

  final Duration latency;
  final Future<String> Function() _loadCatalog;

  /// Ayarlar › Prototip › "Çevrimdışı gibi davran": every call fails like a lost connection.
  bool offline = false;

  @override
  bool get isSample => true;

  List<Map<String, dynamic>> _raw = const [];
  final Map<String, MediaSummary> _media = {};
  final Map<String, int> _popularity = {};

  SessionUser? _user;
  final Map<String, InteractionState> _states = {};
  final Map<(String, LibraryView), DateTime> _addedAt = {};
  final Map<String, DateTime> _likedAt = {};
  final Map<String, DateTime> _judgedAt = {};
  final List<_SampleList> _lists = [];
  final Map<String, List<Review>> _reviews = {};
  final Set<String> _following = {};
  final Set<String> _blocked = {};
  final Map<String, int> _extraFollowers = {};
  int _seq = 0;

  // ---- infrastructure --------------------------------------------------------------------------------------------

  Future<void> _ensureLoaded() async {
    if (_raw.isNotEmpty) return;
    final json = jsonDecode(await _loadCatalog()) as Map<String, dynamic>;
    _raw = (json['media'] as List).cast<Map<String, dynamic>>();
    for (final m in _raw) {
      final s = MediaSummary.fromJson(m);
      _media[s.id] = s;
      _popularity[s.id] = (m['popularity'] as num?)?.toInt() ?? 0;
    }
    _seedCommunityReviews();
  }

  Future<T> _call<T>(T Function() body) async {
    await _ensureLoaded();
    if (latency > Duration.zero) await Future<void>.delayed(latency);
    if (offline) throw const ApiException(ApiErrorKind.offline);
    return body();
  }

  String _id(String prefix) => '$prefix-${DateTime.now().microsecondsSinceEpoch}-${_seq++}';

  static int _hash(String s) {
    var h = 0x811c9dc5;
    for (final c in s.codeUnits) {
      h = ((h ^ c) * 0x01000193) & 0x7fffffff;
    }
    return h;
  }

  List<MediaSummary> get _all => _media.values.toList();

  Map<String, dynamic> _rawOf(String id) =>
      _raw.firstWhere((m) => m['id'] == id, orElse: () => throw const ApiException(ApiErrorKind.notFound));

  InteractionState _stateOf(String id) => _states[id] ?? InteractionState.empty;

  bool _judged(String id) {
    final s = _stateOf(id);
    return s.isWatched || s.inWatchlist || s.reaction != Reaction.none || s.rating != null;
  }

  // ---- taste & matching ------------------------------------------------------------------------------------------

  Map<String, double> _tasteWeights() {
    final w = <String, double>{};
    _states.forEach((id, s) {
      final m = _media[id];
      if (m == null) return;
      // As on the server: a dislike or a poor rating is about that title, never about its genres.
      if (s.reaction == Reaction.dislike) return;
      var v = 0.0;
      if (s.reaction == Reaction.like) v += 1;
      if (s.rating != null) {
        v += (s.rating! - 5.5) / 4;
      } else if (s.isWatched && v == 0) {
        v += 0.3;
      }
      if (v <= 0) return;
      for (final g in m.genres) {
        w[g] = (w[g] ?? 0) + v;
      }
    });
    return w;
  }

  int get _signalCount => _states.values.where((s) => s.reaction != Reaction.none || s.rating != null).length;

  MatchConfidence get _confidence {
    final n = _signalCount;
    if (n == 0) return MatchConfidence.none;
    if (n < 5) return MatchConfidence.low;
    if (n < 15) return MatchConfidence.medium;
    return MatchConfidence.high;
  }

  Match _match(MediaSummary m, [Map<String, double>? weights]) {
    final w = weights ?? _tasteWeights();
    final rating = m.rating?.value ?? 7;
    final liked = m.genres.where((g) => (w[g] ?? 0) > 0).toList()..sort((a, b) => (w[b] ?? 0).compareTo(w[a] ?? 0));
    final score = m.genres.fold<double>(0, (sum, g) => sum + (w[g] ?? 0)) / math.max(1, m.genres.length);
    final jitter = _hash(m.id) % 5;
    final percent = (60 + score.clamp(-2, 3) * 9 + (rating - 7) * 6 + jitter).round().clamp(41, 98);
    final ReasonKind kind;
    if (liked.isNotEmpty && score > 0.2) {
      kind = ReasonKind.tasteMatch;
    } else if (rating >= 8) {
      kind = ReasonKind.highlyRated;
    } else if (w.isNotEmpty && m.genres.every((g) => !w.containsKey(g))) {
      kind = ReasonKind.exploration;
    } else {
      kind = ReasonKind.popular;
    }
    String? similar;
    if (kind == ReasonKind.tasteMatch) {
      for (final e in _states.entries) {
        final other = _media[e.key];
        if (other == null || other.id == m.id) continue;
        if (e.value.reaction == Reaction.like && other.genres.any(m.genres.contains)) {
          similar = other.title;
          break;
        }
      }
    }
    return Match(
      percent,
      _confidence,
      RecommendationReason(
        kind,
        genres: kind == ReasonKind.exploration ? m.genres.take(1).toList() : liked.take(2).toList(),
        similarTitle: similar,
      ),
    );
  }

  Recommended _recommended(MediaSummary m, [Map<String, double>? w]) =>
      Recommended(m, _match(m, w), overview: _rawOf(m.id)['overview'] as String?);

  List<Recommended> _ranked(Iterable<MediaSummary> items) {
    final w = _tasteWeights();
    return items.map((m) => _recommended(m, w)).toList()..sort((a, b) => b.match.percent.compareTo(a.match.percent));
  }

  // ---- auth & account --------------------------------------------------------------------------------------------

  @override
  /// The sample keeps nothing between launches; DEMO mode signs the sample member in at start instead.
  @override
  Future<SessionUser?> restoreSession() async => null;

  @override
  Future<void> logout() async => _resetUserData();

  /// Sample sessions never expire.
  @override
  set onSessionExpired(void Function()? callback) {}

  @override
  Future<SessionUser> login(String email, String password) => _call(() {
    if (password.length < 8) throw const ApiException(ApiErrorKind.invalidCredentials);
    _resetUserData();
    final name = email.split('@').first.split(RegExp(r'[._-]')).where((p) => p.isNotEmpty).map(_capitalize).join(' ');
    _user = SessionUser(
      id: 'me',
      email: email.trim().toLowerCase(),
      displayName: name.isEmpty ? 'CineMatch üyesi' : name,
      memberSince: DateTime(2026, 3, 14),
      onboardingCompleted: true,
    );
    _seedReturningMember();
    return _user!;
  });

  @override
  Future<SessionUser> register(String email, String displayName, String password) => _call(() {
    if (email.trim().toLowerCase() == 'kayitli@ornek.com') {
      throw const ApiException(ApiErrorKind.conflict, 'Bu e-posta adresiyle zaten bir hesap var.');
    }
    _resetUserData();
    _user = SessionUser(
      id: 'me',
      email: email.trim().toLowerCase(),
      displayName: displayName.trim(),
      memberSince: DateTime.now(),
      onboardingCompleted: false,
    );
    return _user!;
  });

  @override
  Future<void> forgotPassword(String email) => _call(() {});

  @override
  Future<void> resetPassword(String token, String newPassword) => _call(() {
    if (token.trim().length < 6) throw const ApiException(ApiErrorKind.validation, 'Bu sıfırlama bağlantısı geçersiz ya da süresi dolmuş.');
  });

  @override
  Future<SessionUser> updateDisplayName(String name) => _call(() => _user = _user!.copyWith(displayName: name.trim()));

  @override
  Future<void> changePassword(String current, String next) => _call(() {
    if (current.length < 8) throw const ApiException(ApiErrorKind.validation, 'Mevcut şifre yanlış.');
  });

  @override
  Future<String> exportData() => _call(() {
    final data = {
      'account': {'email': _user?.email, 'displayName': _user?.displayName, 'memberSince': _user?.memberSince?.toIso8601String()},
      'library': [
        for (final e in _states.entries)
          {
            'title': _media[e.key]?.title,
            'watched': e.value.isWatched,
            'watchlist': e.value.inWatchlist,
            'reaction': e.value.reaction.name,
            'rating': e.value.rating,
          },
      ],
      'lists': [
        for (final l in _lists) {'name': l.name, 'items': l.items.map((i) => _media[i.$1]?.title).toList()},
      ],
      'following': _following.map((id) => sampleMembers.firstWhere((m) => m.id == id).name).toList(),
    };
    return const JsonEncoder.withIndent('  ').convert(data);
  });

  @override
  Future<void> deleteAccount(String password) => _call(() {
    if (password.length < 8) throw const ApiException(ApiErrorKind.validation, 'Şifre yanlış.');
    _resetUserData();
    _user = null;
  });

  void _resetUserData() {
    _states.clear();
    _addedAt.clear();
    _likedAt.clear();
    _judgedAt.clear();
    _lists.clear();
    _following.clear();
    _blocked.clear();
    _extraFollowers.clear();
    for (final list in _reviews.values) {
      list.removeWhere((r) => r.isMine);
    }
  }

  /// A returning member arrives with some history, so every screen has something to show.
  void _seedReturningMember() {
    final byTitle = {for (final m in _all) m.title: m.id};
    void put(String title, InteractionState s, {int daysAgo = 3}) {
      final id = byTitle[title];
      if (id == null) return;
      _states[id] = s;
      final at = DateTime.now().subtract(Duration(days: daysAgo, hours: _hash(title) % 20));
      if (s.inWatchlist) _addedAt[(id, LibraryView.watchlist)] = at;
      if (s.isWatched) _addedAt[(id, LibraryView.watched)] = at;
      if (s.reaction == Reaction.like) _likedAt[id] = at;
      _judgedAt[id] = at;
    }

    put('Interstellar', const InteractionState(isWatched: true, reaction: Reaction.like, rating: 9), daysAgo: 20);
    put('Arrival', const InteractionState(isWatched: true, reaction: Reaction.like, rating: 8), daysAgo: 14);
    put('Whiplash', const InteractionState(isWatched: true, reaction: Reaction.like, rating: 9), daysAgo: 9);
    put('Prisoners', const InteractionState(isWatched: true, reaction: Reaction.like), daysAgo: 7);
    put('Joker', const InteractionState(isWatched: true, reaction: Reaction.dislike, rating: 5), daysAgo: 6);
    put('Dune', const InteractionState(reaction: Reaction.like), daysAgo: 3);
    put('Blade Runner 2049', const InteractionState(reaction: Reaction.like), daysAgo: 5);
    put('Past Lives', const InteractionState(inWatchlist: true), daysAgo: 2);
    put('Severance', const InteractionState(inWatchlist: true), daysAgo: 1);
    put('Perfect Days', const InteractionState(inWatchlist: true), daysAgo: 4);

    final weekend = _SampleList(_id('list'), 'Hafta sonu maratonu', 'Uzun, sürükleyici ve bitince konuşmak isteyeceğin yapımlar.');
    for (final t in ['Dune', 'Dune: Part Two', 'Shōgun', 'Oppenheimer']) {
      final id = byTitle[t];
      if (id != null) weekend.items.add((id, DateTime.now().subtract(Duration(days: 5 + weekend.items.length))));
    }
    weekend.updatedAt = DateTime.now().subtract(const Duration(hours: 3));
    _lists.add(weekend);
    _lists.add(_SampleList(_id('list'), 'Sessiz akşamlar', null)..updatedAt = DateTime.now().subtract(const Duration(days: 2)));
    for (final t in ['Aftersun', 'Perfect Days']) {
      final id = byTitle[t];
      if (id != null) _lists.last.items.add((id, DateTime.now().subtract(const Duration(days: 2))));
    }

    _following.addAll([sampleMembers[0].id, sampleMembers[2].id, sampleMembers[5].id]);
  }

  static String _capitalize(String s) => s.isEmpty ? s : s[0].toUpperCase() + s.substring(1);

  // ---- onboarding ------------------------------------------------------------------------------------------------

  @override
  Future<List<MediaSummary>> onboardingCatalog() =>
      _call(() => (_all..sort((a, b) => (_popularity[b.id] ?? 0).compareTo(_popularity[a.id] ?? 0))).take(24).toList());

  @override
  Future<void> completeOnboarding(Map<String, OnboardingPreference> selections) => _call(() {
    final now = DateTime.now();
    selections.forEach((id, pref) {
      _states[id] = InteractionState(isWatched: true, reaction: pref == OnboardingPreference.dislike ? Reaction.dislike : Reaction.like);
      _addedAt[(id, LibraryView.watched)] = now;
      if (pref != OnboardingPreference.dislike) _likedAt[id] = now;
      _judgedAt[id] = now;
    });
    _user = _user?.copyWith(onboardingCompleted: true);
  });

  // ---- home ------------------------------------------------------------------------------------------------------

  static const _collections = [
    ('top-rated', 'En iyi filmler', 'Interstellar'),
    ('hidden-gems', 'Gizli cevherler', 'Coherence'),
    ('genres', 'Türe göre', 'Parasite'),
    ('moods', 'Ruh Haline Göre', 'Shōgun'),
    ('runtime', 'Süreye Göre', 'Severance'),
    ('new', 'Yeni çıkanlar', 'Dune: Part Two'),
  ];

  @override
  Future<HomeFeed> homeFeed() => _call(() {
    // Home hides what the member already judged (watched, liked, disliked, rated); the watchlist stays.
    bool hidden(MediaSummary m) {
      final s = _stateOf(m.id);
      return s.isWatched || s.reaction != Reaction.none || s.rating != null;
    }

    final ranked = _ranked(_all.where((m) => !hidden(m)));
    final trending = (_all..sort((a, b) => (_popularity[b.id] ?? 0).compareTo(_popularity[a.id] ?? 0))).take(10).toList();
    final watchlist = _all.where((m) => _stateOf(m.id).inWatchlist).toList()
      ..sort(
        (a, b) =>
            (_addedAt[(b.id, LibraryView.watchlist)] ?? DateTime(0)).compareTo(_addedAt[(a.id, LibraryView.watchlist)] ?? DateTime(0)),
      );
    // Tonight: the list first, then "bana göre" titles not seen yet, then the engine's own ranking (as on the server).
    List<HomePick> own(HomePickSource source, bool Function(InteractionState) test) => [
      for (final r in _ranked(_all.where((m) => m.backdropUrl != null && !_stateOf(m.id).isWatched && test(_stateOf(m.id)))))
        HomePick(r.media, r.match, source),
    ];
    final mine = [
      ...own(HomePickSource.watchlist, (s) => s.inWatchlist),
      ...own(HomePickSource.taste, (s) => !s.inWatchlist && s.reaction == Reaction.like),
    ];
    final featured = [
      ...mine,
      for (final r in ranked)
        if (r.media.backdropUrl != null && !mine.any((p) => p.media.id == r.media.id))
          HomePick(r.media, r.match, HomePickSource.recommendation),
    ].take(8).toList();
    final byTitle = {for (final m in _all) m.title: m};
    // As on the server: the day's most watched, at most four of one type, without what was already judged.
    final today = <MediaSummary>[];
    for (final m in _all..sort((a, b) => (_popularity[b.id] ?? 0).compareTo(_popularity[a.id] ?? 0))) {
      if (today.length == 6) break;
      if (m.backdropUrl != null && !hidden(m) && today.where((t) => t.type == m.type).length < 4) today.add(m);
    }
    return HomeFeed(
      today: today,
      featured: featured,
      recommendations: ranked
          .where((r) => !featured.any((f) => f.media.id == r.media.id) && !today.any((t) => t.id == r.media.id))
          .take(10)
          .toList(),
      trending: [for (var i = 0; i < trending.length; i++) RankedMedia(trending[i], i + 1)],
      collections: [for (final c in _collections) DiscoveryCollection(c.$1, c.$2, byTitle[c.$3]?.backdropSmallUrl)],
      watchlist: watchlist,
      listed: {for (final m in watchlist) m.id},
    );
  });

  // ---- catalog & search ------------------------------------------------------------------------------------------

  /// Page size of the sample catalogue, as the API's default.
  static const _pageSize = 24;

  @override
  Future<CatalogPage> catalog(CatalogQuery query, {int page = 1, int? pageSize}) => _call(() {
    // The server presets, approximated on the sample catalogue.
    final q = switch (query.collection) {
      'top-rated' || 'hidden-gems' => query.copyWith(minRating: () => query.minRating ?? 7.5),
      'new' => query.copyWith(yearFrom: () => query.yearFrom ?? 2020),
      _ => query,
    };
    Iterable<MediaSummary> items = _all;
    if (q.type != null) items = items.where((m) => m.type == q.type);
    if (q.genres.isNotEmpty) items = items.where((m) => m.genres.any(q.genres.contains));
    if (q.yearFrom != null) items = items.where((m) => m.year != null && m.year! >= q.yearFrom!);
    if (q.minRating != null) items = items.where((m) => (m.rating?.value ?? 0) >= q.minRating!);
    // As the API: every title with a known runtime at most the limit (series included).
    if (q.maxRuntime != null) items = items.where((m) => m.runtimeMinutes != null && m.runtimeMinutes! <= q.maxRuntime!);
    if (q.personId != null) {
      items = items.where((m) => ((_rawOf(m.id)['credits'] as List).any((c) => c['personId'] == q.personId)));
    }
    final ranked = _ranked(items);
    switch (q.sort) {
      case CatalogSort.popularity:
        ranked.sort((a, b) => (_popularity[b.media.id] ?? 0).compareTo(_popularity[a.media.id] ?? 0));
      case CatalogSort.rating:
        ranked.sort((a, b) => (b.media.rating?.value ?? 0).compareTo(a.media.rating?.value ?? 0));
      case CatalogSort.newest:
        ranked.sort((a, b) => (b.media.year ?? 0).compareTo(a.media.year ?? 0));
      case CatalogSort.match:
        break;
    }
    final genres = {for (final m in _all) ...m.genres}.toList()..sort();
    final size = pageSize ?? _pageSize;
    final start = (page - 1) * size;
    return CatalogPage(
      ranked.skip(start).take(size).toList(),
      ranked.length,
      facetsGenres: genres,
      page: page,
      hasMore: start + size < ranked.length,
      personalized: _user != null && q.sort == CatalogSort.match,
    );
  });

  @override
  Future<List<GenreFacet>> genreFacets() => _call(() {
    final counts = <String, int>{};
    for (final m in _all) {
      for (final g in m.genres) {
        counts[g] = (counts[g] ?? 0) + 1;
      }
    }
    return [for (final e in counts.entries) (genre: e.key, count: e.value)]..sort((a, b) => b.count.compareTo(a.count));
  });

  static const _fold = {
    'ç': 'c', 'ğ': 'g', 'ı': 'i', 'ö': 'o', 'ş': 's', 'ü': 'u', 'â': 'a', 'î': 'i', 'û': 'u', //
    'á': 'a', 'à': 'a', 'ä': 'a', 'ã': 'a', 'å': 'a', 'ā': 'a', 'é': 'e', 'è': 'e', 'ê': 'e', 'ë': 'e', 'ē': 'e', //
    'í': 'i', 'ì': 'i', 'ï': 'i', 'ī': 'i', 'ó': 'o', 'ò': 'o', 'ô': 'o', 'õ': 'o', 'ō': 'o', 'ø': 'o', //
    'ú': 'u', 'ù': 'u', 'ū': 'u', 'ñ': 'n', 'ß': 'ss', 'æ': 'ae', 'œ': 'oe',
  };

  /// Search form of a text: Turkish-aware lower case, accents folded, every run of non letters/digits one space.
  /// "Spider-Man: No Way Home" → "spider man no way home".
  static String normalize(String s) {
    final lower = s.replaceAll('I', 'ı').replaceAll('İ', 'i').toLowerCase();
    final folded = lower.split('').map((c) => _fold[c] ?? c).join();
    return folded.replaceAll(RegExp(r'[^a-z0-9]+'), ' ').trim();
  }

  /// True when [query] occurs in [text], ignoring case, accents, punctuation and spacing ("spiderman", "blade  runner").
  static bool textMatches(String text, String query) {
    final t = normalize(text), q = normalize(query);
    if (q.isEmpty) return false;
    return t.contains(q) || t.replaceAll(' ', '').contains(q.replaceAll(' ', ''));
  }

  @override
  Future<CatalogPage> searchTitles(String q, {int page = 1}) => _call(() {
    final n = normalize(q);
    final media = _all.where((m) => textMatches(m.title, n) || textMatches(_rawOf(m.id)['originalTitle'] as String? ?? '', n));
    final ranked = _ranked(media);
    final start = (page - 1) * _pageSize;
    return CatalogPage(
      ranked.skip(start).take(_pageSize).toList(),
      ranked.length,
      facetsGenres: const [],
      page: page,
      hasMore: start + _pageSize < ranked.length,
    );
  });

  @override
  Future<SearchResults> search(String q) => _call(() {
    final n = normalize(q);
    if (n.replaceAll(' ', '').length < 2) return const SearchResults([], []);
    // Films and series alike: the catalogue is searched without a type filter.
    final media = _all.where((m) {
      final raw = _rawOf(m.id);
      return textMatches(m.title, n) || textMatches(raw['originalTitle'] as String? ?? '', n);
    });
    final people = <String, PersonSummary>{};
    for (final raw in _raw) {
      for (final c in (raw['credits'] as List)) {
        final name = c['name'] as String;
        if (!textMatches(name, n)) continue;
        final id = c['personId'] as String;
        final prev = people[id];
        people[id] = PersonSummary(id, name, [...?prev?.knownFor, raw['title'] as String]);
      }
    }
    return SearchResults(_ranked(media).take(searchLimit).toList(), people.values.take(6).toList());
  });

  // ---- detail ----------------------------------------------------------------------------------------------------

  @override
  Future<MediaDetail> detail(String id) => _call(() {
    final raw = _rawOf(id);
    return MediaDetail.fromJson(raw, _match(_media[id]!));
  });

  @override
  Future<List<Recommended>> similar(String id) => _call(() {
    final base = _media[id];
    if (base == null) throw const ApiException(ApiErrorKind.notFound);
    final w = _tasteWeights();
    final scored = _all.where((m) => m.id != id && _stateOf(m.id).reaction != Reaction.dislike && !_stateOf(m.id).isWatched).map((m) {
      final overlap = m.genres.where(base.genres.contains).length / math.max(1, base.genres.length);
      final r = _recommended(m, w);
      return (r, overlap * 0.65 + r.match.percent / 100 * 0.35 + (m.type == base.type ? 0.05 : 0));
    }).toList()..sort((a, b) => b.$2.compareTo(a.$2));
    return scored.take(10).map((e) => e.$1).toList();
  });

  static const _services = ['Netflix', 'Prime Video', 'Disney+', 'MUBI', 'BluTV', 'Apple TV'];

  /// The sample layer has no video source: no trailer, so the button stays hidden instead of opening a made-up video.
  @override
  Future<Trailer?> trailer(String id) => _call(() => null);

  @override
  Future<PersonDetail> person(String id) => _call(() {
    String? name, profileUrl;
    final roles = <CreditRole, int>{};
    final titles = <String>{};
    for (final raw in _raw) {
      for (final c in (raw['credits'] as List)) {
        if (c['personId'] != id) continue;
        name ??= c['name'] as String;
        profileUrl ??= c['profileUrl'] as String?;
        final role = CreditRole.parse(c['role'] as String);
        roles[role] = (roles[role] ?? 0) + 1;
        titles.add(raw['id'] as String);
      }
    }
    if (name == null) throw const ApiException(ApiErrorKind.notFound);
    final ordered = roles.keys.toList()..sort((a, b) => roles[b]!.compareTo(roles[a]!));
    return PersonDetail(id: id, name: name, profileUrl: profileUrl, roles: ordered, titleCount: titles.length, isSample: true);
  });

  @override
  Future<Availability> availability(String id) => _call(() {
    final h = _hash(id);
    if (h % 5 == 0) return const Availability(AvailabilityStatus.noOffers, [], isSample: true);
    final offers = <StreamingOffer>[
      StreamingOffer(_services[h % _services.length], OfferType.subscription),
      if (h % 3 == 0) StreamingOffer(_services[(h ~/ 7) % _services.length], OfferType.subscription),
      const StreamingOffer('Apple TV', OfferType.rent),
      const StreamingOffer('Google Play', OfferType.buy),
    ];
    final unique = {for (final o in offers) '${o.service}${o.type}': o}.values.toList();
    return Availability(AvailabilityStatus.available, unique, isSample: true);
  });

  // ---- interactions ----------------------------------------------------------------------------------------------

  @override
  Future<InteractionState> state(String mediaId) => _call(() => _stateOf(mediaId));

  @override
  Future<InteractionState> interact(String mediaId, InteractionAction action, {required InteractionSource source}) => _call(() {
    final next = applyAction(_stateOf(mediaId), action);
    _record(mediaId, _stateOf(mediaId), next);
    return next;
  });

  @override
  Future<InteractionState> rate(String mediaId, int? rating) => _call(() {
    final prev = _stateOf(mediaId);
    // A rating implies "watched", as on the server.
    final next = prev.copyWith(rating: () => rating, isWatched: rating != null ? true : prev.isWatched);
    _record(mediaId, prev, next);
    return next;
  });

  void _record(String id, InteractionState prev, InteractionState next) {
    final now = DateTime.now();
    if (!prev.inWatchlist && next.inWatchlist) _addedAt[(id, LibraryView.watchlist)] = now;
    if (!prev.isWatched && next.isWatched) _addedAt[(id, LibraryView.watched)] = now;
    if (prev.reaction != Reaction.like && next.reaction == Reaction.like) _likedAt[id] = now;
    _judgedAt[id] = now;
    if (next.isEmpty) {
      _states.remove(id);
    } else {
      _states[id] = next;
    }
  }

  /// Pure state transition shared by the optimistic UI and this sample backend (same rules as the API).
  static InteractionState applyAction(InteractionState s, InteractionAction a) => switch (a) {
    InteractionAction.like => s.copyWith(reaction: Reaction.like),
    InteractionAction.dislike => s.copyWith(reaction: Reaction.dislike),
    InteractionAction.clearReaction => s.copyWith(reaction: Reaction.none),
    InteractionAction.skip => s,
    InteractionAction.watchlistAdd => s.copyWith(inWatchlist: !s.isWatched),
    InteractionAction.watchlistRemove => s.copyWith(inWatchlist: false),
    InteractionAction.watched => s.copyWith(isWatched: true, inWatchlist: false),
    InteractionAction.unwatched => s.copyWith(isWatched: false, rating: () => null),
  };

  // ---- reviews ---------------------------------------------------------------------------------------------------

  void _seedCommunityReviews() {
    final ids = _raw.map((m) => m['id'] as String).toList();
    for (var i = 0; i < ids.length; i++) {
      final h = _hash(ids[i]);
      final count = h % 4;
      final rating = (_media[ids[i]]!.rating?.value ?? 7).round();
      _reviews[ids[i]] = [
        for (var k = 0; k < count; k++)
          Review(
            id: 'r-$i-$k',
            mediaId: ids[i],
            authorId: sampleMembers[(h + k * 3) % sampleMembers.length].id,
            authorName: sampleMembers[(h + k * 3) % sampleMembers.length].name,
            body: sampleReviewTexts[(h + k) % sampleReviewTexts.length].$1,
            containsSpoilers: sampleReviewTexts[(h + k) % sampleReviewTexts.length].$2,
            rating: (rating + (k == 1 ? -1 : k)).clamp(1, 10),
            createdAt: DateTime.now().subtract(Duration(days: 2 + (h + k * 11) % 60, hours: k * 5)),
            isEdited: k == 2,
          ),
      ];
    }
  }

  @override
  Future<PageOf<Review>> reviews(String mediaId, {int page = 1}) => _call(() {
    final list = [...?_reviews[mediaId]?.where((r) => !_blocked.contains(r.authorId))]
      ..sort((a, b) {
        if (a.isMine != b.isMine) return a.isMine ? -1 : 1;
        return b.createdAt.compareTo(a.createdAt);
      });
    return PageOf.slice(list, page, PageSizes.reviews);
  });

  @override
  Future<CommunitySummary> community(String mediaId) => _call(() {
    final base = (_media[mediaId]?.rating?.value ?? 7).round();
    final h = _hash(mediaId);
    final dist = List<int>.generate(10, (i) {
      final d = (i + 1 - base).abs();
      return d > 3 ? (h + i) % 2 : math.max(0, 9 - d * 3 + (h >> i) % 3);
    });
    final mine = _stateOf(mediaId).rating;
    if (mine != null) dist[mine - 1]++;
    final total = dist.fold<int>(0, (a, b) => a + b);
    final sum = [for (var i = 0; i < 10; i++) dist[i] * (i + 1)].fold<int>(0, (a, b) => a + b);
    return CommunitySummary(
      ratingCount: total,
      average: total == 0 ? null : sum / total,
      distribution: dist,
      reviewCount: _reviews[mediaId]?.where((r) => !_blocked.contains(r.authorId)).length ?? 0,
      mine: _reviews[mediaId]?.where((r) => r.isMine).firstOrNull,
    );
  });

  @override
  Future<Review> saveReview(String mediaId, String body, bool containsSpoilers, {bool notSpoiler = false}) => _call(() {
    final list = _reviews.putIfAbsent(mediaId, () => []);
    final i = list.indexWhere((r) => r.isMine);
    final rating = _stateOf(mediaId).rating;
    if (i >= 0) {
      return list[i] = list[i].copyWith(
        body: body.trim(),
        containsSpoilers: containsSpoilers,
        spoilerSuspected: false,
        rating: () => rating,
        isEdited: true,
      );
    }
    final review = Review(
      id: _id('review'),
      mediaId: mediaId,
      authorId: 'me',
      authorName: _user?.displayName ?? 'Sen',
      body: body.trim(),
      containsSpoilers: containsSpoilers,
      rating: rating,
      createdAt: DateTime.now(),
      isMine: true,
    );
    list.insert(0, review);
    return review;
  });

  @override
  Future<void> deleteReview(String mediaId) => _call(() => _reviews[mediaId]?.removeWhere((r) => r.isMine));

  @override
  Future<void> reportReview(String reviewId, String reason) => _call(() {
    for (final list in _reviews.values) {
      final i = list.indexWhere((r) => r.id == reviewId);
      if (i >= 0) list[i] = list[i].copyWith(viewerReported: true);
    }
  });

  @override
  Future<PageOf<(Review, MediaSummary)>> myReviews({int page = 1}) => _call(
    () => PageOf.slice(
      [
        for (final e in _reviews.entries)
          for (final r in e.value.where((r) => r.isMine)) (r, _media[e.key]!),
      ]..sort((a, b) => b.$1.createdAt.compareTo(a.$1.createdAt)),
      page,
      PageSizes.myReviews,
    ),
  );

  // ---- swipe -----------------------------------------------------------------------------------------------------

  @override
  Future<SwipeBatch> swipeBatch(int limit, List<String> exclude, SwipeTypeFilter type) => _call(() {
    final pool = _all.where((m) {
      if (_judged(m.id) || exclude.contains(m.id)) return false;
      return switch (type) {
        SwipeTypeFilter.all => true,
        SwipeTypeFilter.movie => m.type == MediaType.movie,
        SwipeTypeFilter.tv => m.type == MediaType.tvShow,
      };
    });
    final ranked = _ranked(pool);
    return SwipeBatch(ranked.take(limit).toList(), ranked.length > limit, _signalCount, _confidence);
  });

  // ---- tonight ---------------------------------------------------------------------------------------------------

  static const moodGenres = {
    Mood.calm: ['Dram', 'Romantik', 'Müzik'],
    Mood.thrilling: ['Gerilim', 'Aksiyon', 'Suç', 'Macera'],
    Mood.thoughtful: ['Dram', 'Bilim Kurgu', 'Gizem', 'Tarih'],
    Mood.fun: ['Komedi', 'Macera', 'Müzik'],
    Mood.romantic: ['Romantik', 'Dram'],
    Mood.dark: ['Suç', 'Gerilim', 'Gizem', 'Savaş'],
  };

  @override
  Future<TonightDecision> tonight(TonightChoices c, List<String> exclude, int round) => _call(() {
    final genres = moodGenres[c.mood]!;
    final limit = switch ((c.type, c.time)) {
      (_, TonightTime.any || null) => null,
      (TonightType.tv, TonightTime.short) => 30,
      (TonightType.tv, TonightTime.medium) => 60,
      (_, TonightTime.short) => 90,
      (_, TonightTime.medium) => 120,
    };
    bool typeOk(MediaSummary m) => switch (c.type) {
      TonightType.movie => m.type == MediaType.movie,
      TonightType.tv => m.type == MediaType.tvShow,
      _ => true,
    };
    bool timeOk(MediaSummary m) => limit == null || m.type == MediaType.tvShow || (m.runtimeMinutes ?? 0) <= limit;
    final base = _all.where(
      (m) => typeOk(m) && !exclude.contains(m.id) && !_stateOf(m.id).isWatched && _stateOf(m.id).reaction != Reaction.dislike,
    );

    var relaxed = <Relaxation>[];
    var pool = base.where((m) => timeOk(m) && m.genres.any(genres.contains)).toList();
    if (pool.isEmpty) {
      pool = base.where((m) => m.genres.any(genres.contains)).toList();
      relaxed = [Relaxation.runtime];
    }
    if (pool.isEmpty) {
      pool = base.toList();
      relaxed = [Relaxation.runtime, Relaxation.mood];
    }
    if (pool.isEmpty) {
      return TonightDecision(round == 0 ? TonightStatus.empty : TonightStatus.exhausted, null, const [], canReroll: false);
    }
    final w = _tasteWeights();
    final ranked = pool.map((m) => _recommended(m, w)).toList()
      ..sort((a, b) {
        final ga = a.media.genres.where(genres.contains).length, gb = b.media.genres.where(genres.contains).length;
        return (b.match.percent + gb * 4).compareTo(a.match.percent + ga * 4);
      });
    TonightPick pick(Recommended r) => TonightPick(
      media: r.media,
      overview: r.overview,
      matchPercent: _user == null ? null : r.match.percent,
      moodGenres: r.media.genres.where(genres.contains).toList(),
      tasteGenres: r.match.reason?.kind == ReasonKind.tasteMatch ? r.match.reason!.genres : const [],
      similarTitle: r.match.reason?.similarTitle,
      fitsTime: timeOk(r.media),
      relaxed: relaxed,
    );
    return TonightDecision(
      TonightStatus.decided,
      pick(ranked.first),
      ranked.skip(1).take(2).map(pick).toList(),
      canReroll: ranked.length > 3,
    );
  });

  // ---- trends ----------------------------------------------------------------------------------------------------

  @override
  Future<TrendPage> trends(TrendWindow window, MediaType? type) => _call(() {
    final items = _all.where((m) => type == null || m.type == type).toList()
      ..sort((a, b) {
        int score(MediaSummary m) =>
            (_popularity[m.id] ?? 0) * 10 + (window == TrendWindow.day ? (_hash('day${m.id}') % 220) : (m.year ?? 0) % 7);
        return score(b).compareTo(score(a));
      });
    final w = _tasteWeights();
    return TrendPage([
      for (var i = 0; i < items.length; i++)
        TrendItem(items[i], i + 1, _user == null ? null : _match(items[i], w).percent, _stateOf(items[i].id).inWatchlist),
    ], DateTime.now().subtract(Duration(hours: window == TrendWindow.day ? 2 : 9)));
  });

  // ---- library ---------------------------------------------------------------------------------------------------

  @override
  Future<PageOf<LibraryItem>> library(LibraryView view, {MediaType? type, int page = 1}) => _call(() {
    bool inView(InteractionState s) => switch (view) {
      LibraryView.watchlist => s.inWatchlist,
      LibraryView.watched => s.isWatched,
      LibraryView.loved => s.isWatched && s.reaction == Reaction.like,
      LibraryView.taste => !s.isWatched && s.reaction == Reaction.like,
    };
    final w = _tasteWeights();
    final all = [
      for (final e in _states.entries)
        if (inView(e.value) && _media[e.key] != null && (type == null || _media[e.key]!.type == type))
          LibraryItem(
            _media[e.key]!,
            e.value,
            _addedAt[(e.key, view)] ?? _likedAt[e.key] ?? DateTime.now(),
            _match(_media[e.key]!, w).percent,
          ),
    ]..sort((a, b) => b.addedAt!.compareTo(a.addedAt!));
    return PageOf.slice(all, page, PageSizes.library);
  });

  @override
  Future<LibraryCounts> libraryCounts() => _call(_counts);

  LibraryCounts _counts() => LibraryCounts(
    watchlist: _states.values.where((s) => s.inWatchlist).length,
    watched: _states.values.where((s) => s.isWatched).length,
    liked: _states.values.where((s) => s.reaction == Reaction.like).length,
    loved: _states.values.where((s) => s.isWatched && s.reaction == Reaction.like).length,
  );

  // ---- lists -----------------------------------------------------------------------------------------------------

  ListSummary _summary(_SampleList l, {String? membershipFor}) => ListSummary(
    id: l.id,
    name: l.name,
    description: l.description,
    itemCount: l.items.length,
    previewPosters: l.items.map((i) => _media[i.$1]?.posterSmallUrl).whereType<String>().take(4).toList(),
    updatedAt: l.updatedAt,
    containsMedia: membershipFor == null ? null : l.items.any((i) => i.$1 == membershipFor),
    isPublic: l.isPublic,
  );

  _SampleList _list(String id) => _lists.firstWhere((l) => l.id == id, orElse: () => throw const ApiException(ApiErrorKind.notFound));

  @override
  Future<List<ListSummary>> lists({String? membershipFor}) => _call(
    () => (_lists.toList()..sort((a, b) => b.updatedAt.compareTo(a.updatedAt)))
        .map((l) => _summary(l, membershipFor: membershipFor))
        .toList(),
  );

  @override
  Future<ListDetail> listDetail(String id, {int page = 1}) => _call(() {
    final l = _list(id);
    final w = _tasteWeights();
    final all = [
      for (final i in l.items.reversed)
        if (_media[i.$1] != null) ListItem(_media[i.$1]!, i.$2, _match(_media[i.$1]!, w).percent),
    ];
    return ListDetail(_summary(l), PageOf.slice(all, page, PageSizes.listItems));
  });

  void _validateName(String name, {String? except}) {
    final n = name.trim();
    if (n.isEmpty) throw const ApiException(ApiErrorKind.validation, 'Listeye bir ad ver.');
    if (_lists.any((l) => l.id != except && SampleApi.normalize(l.name) == SampleApi.normalize(n))) {
      throw const ApiException(ApiErrorKind.conflict, 'Bu adda bir listen zaten var.');
    }
  }

  @override
  Future<ListSummary> createList(String name, String? description, {bool? isPublic}) => _call(() {
    _validateName(name);
    final l = _SampleList(_id('list'), name.trim(), description?.trim().isEmpty ?? true ? null : description!.trim())
      ..isPublic = isPublic ?? false;
    _lists.add(l);
    return _summary(l);
  });

  @override
  Future<ListSummary> updateList(String id, String name, String? description, {bool? isPublic}) => _call(() {
    _validateName(name, except: id);
    final l = _list(id)
      ..isPublic = isPublic ?? _list(id).isPublic
      ..name = name.trim()
      ..description = description?.trim().isEmpty ?? true ? null : description!.trim()
      ..updatedAt = DateTime.now();
    return _summary(l);
  });

  // ---- activity (sample): one review per followed member, and one member who follows you ------------------------------

  bool _notificationsSeen = false;

  List<FeedItem> _sampleFeed() {
    final followed = sampleMembers.where((m) => _following.contains(m.id)).toList();
    return [
      for (final (i, m) in followed.indexed)
        () {
          final media = _all[_hash(m.id) % _all.length];
          final (text, spoilers) = sampleReviewTexts[_hash(m.name) % sampleReviewTexts.length];
          return FeedItem(
            reviewId: 'feed-${m.id}',
            authorId: m.id,
            authorName: m.name,
            mediaId: media.id,
            mediaTitle: media.title,
            mediaYear: media.year,
            posterSmallUrl: media.posterSmallUrl,
            body: text,
            containsSpoilers: spoilers,
            rating: 6 + _hash(m.id) % 4,
            createdAt: DateTime.now().subtract(Duration(hours: 5 + i * 21)),
          );
        }(),
    ];
  }

  @override
  Future<PageOf<FeedItem>> feed({int page = 1}) => _call(() => PageOf.slice(_sampleFeed(), page, 10));

  @override
  Future<NotificationList> notifications() => _call(() {
    final follower = sampleMembers.firstWhere(
      (m) => !_following.contains(m.id) && !_blocked.contains(m.id),
      orElse: () => sampleMembers.last,
    );
    final items = [
      AppNotification(
        kind: NotificationKind.newFollower,
        actorId: follower.id,
        actorName: follower.name,
        occurredAt: DateTime.now().subtract(const Duration(hours: 2)),
        isUnread: !_notificationsSeen,
      ),
      for (final f in _sampleFeed())
        AppNotification(
          kind: NotificationKind.followeeReview,
          actorId: f.authorId,
          actorName: f.authorName,
          mediaId: f.mediaId,
          mediaTitle: f.mediaTitle,
          occurredAt: f.createdAt,
          isUnread: !_notificationsSeen,
        ),
    ]..sort((a, b) => b.occurredAt.compareTo(a.occurredAt));
    return NotificationList(items, _notificationsSeen ? 0 : items.length);
  });

  @override
  Future<int> unreadNotifications() => _call(() => _notificationsSeen ? 0 : 1 + _following.length);

  @override
  Future<void> markNotificationsSeen() => _call(() => _notificationsSeen = true);

  @override
  Future<void> deleteList(String id) => _call(() => _lists.removeWhere((l) => l.id == id));

  @override
  Future<bool> setListMembership(String listId, String mediaId, bool inList) => _call(() {
    final l = _list(listId);
    l.items.removeWhere((i) => i.$1 == mediaId);
    if (inList) l.items.add((mediaId, DateTime.now()));
    l.updatedAt = DateTime.now();
    return inList;
  });

  // ---- profile & social ------------------------------------------------------------------------------------------

  @override
  Future<Profile> profile() => _call(() {
    final w = _tasteWeights();
    final positive = _states.values.where((s) => s.reaction == Reaction.like || (s.rating ?? 0) >= 7).length;
    final top = (w.entries.where((e) => e.value > 0).toList()..sort((a, b) => b.value.compareTo(a.value))).take(6).toList();
    final maxW = top.isEmpty ? 1.0 : top.first.value;
    final less = (w.entries.where((e) => e.value < 0).toList()..sort((a, b) => a.value.compareTo(b.value)))
        .map((e) => e.key)
        .take(3)
        .toList();
    final liked = _states.entries
        .where((e) => e.value.reaction == Reaction.like)
        .map((e) => _media[e.key])
        .whereType<MediaSummary>()
        .toList();
    final movies = liked.where((m) => m.type == MediaType.movie).length;
    final rated = _states.values.where((s) => s.rating != null).toList();
    final years = liked.map((m) => m.year).whereType<int>().toList();
    String? era;
    if (years.isNotEmpty) {
      final decades = <int, int>{};
      for (final y in years) {
        decades[y ~/ 10 * 10] = (decades[y ~/ 10 * 10] ?? 0) + 1;
      }
      final best = decades.entries.reduce((a, b) => a.value >= b.value ? a : b).key;
      era = best >= 2020 ? '2020 sonrası' : '$best’ler';
    }
    return Profile(
      displayName: _user?.displayName ?? '',
      email: _user?.email ?? '',
      memberSince: _user?.memberSince ?? DateTime.now(),
      counts: _counts(),
      taste: Taste(
        stage: positive == 0 ? TasteStage.starting : (positive < 8 ? TasteStage.forming : TasteStage.strong),
        positiveCount: positive,
        topGenres: [for (final e in top) GenreShare(e.key, e.value / maxW)],
        lessPreferred: less,
        movieShare: liked.isEmpty ? null : movies / liked.length,
        favoriteEra: era,
        ratedCount: rated.length,
        averageRating: rated.isEmpty ? null : rated.map((s) => s.rating!).reduce((a, b) => a + b) / rated.length,
        representative: liked.take(6).toList(),
      ),
    );
  });

  UserCard _card(SampleMember m) => UserCard(
    id: m.id,
    displayName: m.name,
    followerCount: m.followers + (_extraFollowers[m.id] ?? 0),
    isFollowing: _following.contains(m.id),
  );

  @override
  Future<PageOf<UserCard>> searchUsers(String q, {int page = 1}) => _call(() {
    final n = normalize(q.trim());
    if (n.length < 2) return const PageOf([], totalCount: 0);
    return PageOf.slice(
      sampleMembers.where((m) => !_blocked.contains(m.id) && normalize(m.name).contains(n)).map(_card).toList(),
      page,
      PageSizes.userSearch,
    );
  });

  @override
  Future<FollowingPage> following({int page = 1}) => _call(
    () => FollowingPage(
      PageOf.slice(sampleMembers.where((m) => _following.contains(m.id)).map(_card).toList(), page, PageSizes.following),
      1,
      _following.length,
    ),
  );

  @override
  Future<PublicProfile> publicProfile(String id) => _call(() {
    final m = sampleMembers.firstWhere((m) => m.id == id, orElse: () => throw const ApiException(ApiErrorKind.notFound));
    if (_blocked.contains(id)) {
      return PublicProfile(
        id: m.id,
        displayName: m.name,
        followerCount: 0,
        followingCount: 0,
        isFollowing: false,
        isSelf: false,
        isBlocked: true,
      );
    }
    final c = _card(m);
    return PublicProfile(
      id: m.id,
      displayName: m.name,
      followerCount: c.followerCount,
      followingCount: m.following,
      isFollowing: c.isFollowing,
      isSelf: false,
      taste: m.genres.isEmpty
          ? null
          : Taste(
              stage: m.genres.length > 2 ? TasteStage.strong : TasteStage.forming,
              positiveCount: m.followers,
              topGenres: [for (var i = 0; i < m.genres.length; i++) GenreShare(m.genres[i], 1 - i * 0.22)],
              lessPreferred: const [],
              movieShare: m.movieShare,
              favoriteEra: m.era,
              representative: _all.where((x) => x.genres.contains(m.genres.first)).take(4).toList(),
            ),
    );
  });

  @override
  Future<bool> setFollow(String userId, bool follow) => _call(() {
    if (follow) {
      _following.add(userId);
      _extraFollowers[userId] = 1;
    } else {
      _following.remove(userId);
      _extraFollowers.remove(userId);
    }
    return follow;
  });

  @override
  Future<List<BlockedUser>> blockedUsers() =>
      _call(() => [for (final m in sampleMembers.where((m) => _blocked.contains(m.id))) BlockedUser(m.id, m.name)]);

  @override
  Future<void> blockUser(String userId) => _call(() {
    _blocked.add(userId);
    _following.remove(userId);
    _extraFollowers.remove(userId);
  });

  @override
  Future<void> unblockUser(String userId) => _call(() => _blocked.remove(userId));

  @override
  Future<void> reportMember(String userId, String reason) => _call(() {});
}

class _SampleList {
  _SampleList(this.id, this.name, this.description) : updatedAt = DateTime.now();
  final String id;
  String name;
  String? description;
  DateTime updatedAt;
  bool isPublic = false;
  final List<(String, DateTime)> items = [];
}
