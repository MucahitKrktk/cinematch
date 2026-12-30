import 'dart:async';
import 'dart:convert';
import 'dart:io';

import '../api.dart';
import '../models.dart';
import 'token_store.dart';
import 'transport.dart';

/// [CineMatchApi] over the real CineMatch API (`/api/v1`), with the web client's contracts
/// (apps/web/src/**/api/*.ts).
///
/// Session: the access token comes in the response body and stays in memory; the refresh token comes as the
/// httpOnly cookie `cinematch_rt` (path /api/v1/auth). A native app has no cookie jar, so the client keeps that one
/// cookie in the platform's secure storage and sends it only to the auth endpoints that read it. Tokens are never
/// logged. A 401 on a signed-in call renews the access token once and retries; when renewal is refused the session is
/// over ([onSessionExpired]). Unreachable servers surface as [ApiErrorKind.offline] — there is no fallback to sample
/// data.
class HttpApi implements CineMatchApi {
  HttpApi(String baseUrl, {required this.tokens, Transport? transport, this.country = 'TR'})
    : _base = Uri.parse(baseUrl.endsWith('/') ? baseUrl.substring(0, baseUrl.length - 1) : baseUrl),
      _send = transport ?? ioTransport();

  final Uri _base;
  final Transport _send;

  /// Where the refresh token is kept between launches.
  final RefreshTokenStore tokens;

  /// Streaming availability region (GET /media/{id}/availability?country=…).
  final String country;

  static const _cookieName = 'cinematch_rt';

  String? _accessToken;
  DateTime? _accessExpires;
  Future<bool>? _refreshing;

  /// Which sign-in an answer belongs to: bumped whenever the session is dropped or replaced (login, logout, expiry).
  /// A late answer from an earlier session (e.g. a refresh of the account just signed out of) changes nothing.
  int _session = 0;
  void Function()? _onSessionExpired;

  /// Viewer-specific answers kept between calls; dropped when the session changes.
  final Map<String, InteractionState> _detailStates = {};
  SessionUser? _user;

  /// Genre label (as titles carry it) → slug (as the catalog filter takes it); shared, not personal.
  Map<String, String>? _genreSlugs;
  List<GenreFacet>? _facets;

  @override
  bool get isSample => false;

  @override
  set onSessionExpired(void Function()? callback) => _onSessionExpired = callback;

  // ---- transport -------------------------------------------------------------------------------------------------

  Uri _uri(String path, [Map<String, Object?> query = const {}]) {
    final params = <String, List<String>>{};
    query.forEach((key, value) {
      if (value == null || (value is Iterable && value.isEmpty)) return;
      params[key] = value is Iterable ? [for (final v in value) '$v'] : ['$value'];
    });
    return _base.replace(path: '${_base.path}$path', queryParameters: params.isEmpty ? null : params);
  }

  Future<HttpResponseData> _exchange(String method, Uri uri, {Object? body, String? bearer, String? refreshCookie}) async {
    final session = _session;
    final HttpResponseData res;
    try {
      res = await _send(
        HttpRequestData(
          method,
          uri,
          headers: {
            'Accept': 'application/json',
            if (body != null) 'Content-Type': 'application/json; charset=utf-8',
            if (bearer != null) 'Authorization': 'Bearer $bearer',
            if (refreshCookie != null) 'Cookie': '$_cookieName=$refreshCookie',
          },
          body: body == null ? null : jsonEncode(body),
        ),
      );
    } on SocketException {
      throw const ApiException(ApiErrorKind.offline);
    } on TimeoutException {
      throw const ApiException(ApiErrorKind.offline);
    } on HandshakeException {
      throw const ApiException(ApiErrorKind.offline);
    } on HttpException {
      throw const ApiException(ApiErrorKind.offline);
    }
    if (session == _session) await _storeRefreshCookie(res);
    return res;
  }

  /// Keeps (or forgets) the refresh token from a `Set-Cookie: cinematch_rt=…` answer.
  Future<void> _storeRefreshCookie(HttpResponseData res) async {
    for (final header in res.headers['set-cookie'] ?? const <String>[]) {
      final parts = header.split(';').map((p) => p.trim()).toList();
      if (!parts.first.startsWith('$_cookieName=')) continue;
      final value = parts.first.substring(_cookieName.length + 1);
      var expired = value.isEmpty;
      for (final attribute in parts.skip(1)) {
        final lower = attribute.toLowerCase();
        if (lower.startsWith('max-age=')) expired |= (int.tryParse(attribute.substring(8)) ?? 1) <= 0;
        if (lower.startsWith('expires=')) {
          try {
            expired |= HttpDate.parse(attribute.substring(8)).isBefore(DateTime.now());
          } on HttpException {
            // An unreadable date leaves the decision to the value.
          }
        }
      }
      if (expired) {
        await tokens.clear();
      } else {
        await tokens.write(value);
      }
    }
  }

  /// A signed-in call: renews the access token when it is (about to be) stale, and once more after a 401.
  Future<dynamic> _call(
    String method,
    String path, {
    Map<String, Object?> query = const {},
    Object? body,
    Map<Object, String> messages = const {},
  }) async {
    final uri = _uri(path, query);
    final session = _session;
    if (_user == null && _accessToken == null) {
      // Browsing without an account: public endpoints answer, members-only ones say so (never a "session expired").
      final res = await _exchange(method, uri, body: body);
      if (res.status == 401) throw const ApiException(ApiErrorKind.signInRequired, 'Bunun için bir hesap gerekli.');
      return _decode(res, messages);
    }
    if (_accessToken == null || _stale) await _renewOrExpire(session);
    final used = _accessToken;
    var res = await _exchange(method, uri, body: body, bearer: used);
    if (res.status == 401) {
      // Several calls can fail with the same old token: only the first renews, the others retry with its result.
      if (_accessToken == used) await _renewOrExpire(session, force: true);
      if (session != _session) _expire(session);
      res = await _exchange(method, uri, body: body, bearer: _accessToken);
      if (res.status == 401) _expire(session);
    }
    return _decode(res, messages);
  }

  /// An anonymous call (auth endpoints); never touches the session.
  Future<dynamic> _anonymous(
    String method,
    String path, {
    Object? body,
    bool withRefreshCookie = false,
    Map<Object, String> messages = const {},
  }) async {
    final res = await _exchange(method, _uri(path), body: body, refreshCookie: withRefreshCookie ? await tokens.read() : null);
    return _decode(res, messages);
  }

  bool get _stale => _accessExpires != null && DateTime.now().isAfter(_accessExpires!.subtract(const Duration(seconds: 30)));

  /// A network failure here propagates as offline: only a refused refresh ends the session.
  Future<void> _renewOrExpire(int session, {bool force = false}) async {
    if (!force && _accessToken != null && !_stale) return;
    if (!await _renew()) _expire(session);
  }

  /// Ends [session] if it is still the current one (a call from an earlier sign-in never signs the new one out).
  Never _expire(int session) {
    if (session == _session) {
      final hadSession = _user != null || _accessToken != null;
      _forgetSession();
      if (hadSession) _onSessionExpired?.call();
    }
    throw const ApiException(ApiErrorKind.sessionExpired, 'Oturumun sona erdi. Lütfen yeniden giriş yap.');
  }

  /// One refresh at a time; false when the server no longer accepts the refresh token (or there is none).
  Future<bool> _renew() => _refreshing ??= _doRenew().whenComplete(() => _refreshing = null);

  Future<bool> _doRenew() async {
    final session = _session;
    final token = await tokens.read();
    if (token == null) return false;
    final res = await _exchange('POST', _uri('/auth/refresh'), refreshCookie: token);
    if (session != _session) return false; // signed out or into another account meanwhile
    if (res.status == 401) {
      await tokens.clear();
      return false;
    }
    _acceptAuth(_decode(res) as Map<String, dynamic>);
    return true;
  }

  SessionUser _acceptAuth(Map<String, dynamic> j) {
    _accessToken = j['accessToken'] as String;
    _accessExpires = DateTime.tryParse(j['accessTokenExpiresAtUtc'] as String? ?? '');
    return _user = _sessionUser(j['user'] as Map<String, dynamic>);
  }

  void _forgetSession() {
    _session++;
    _refreshing = null;
    _accessToken = null;
    _accessExpires = null;
    _user = null;
    _detailStates.clear();
  }

  /// Turkish copy per invalid field (the web client's wording). Server texts are English and never shown.
  static const _fieldMessages = {
    'email': 'Geçerli bir e-posta adresi gir.',
    'password': 'Şifre en az 8 karakter olmalı; bir harf ve bir rakam içermeli.',
    'displayName': 'Adın 2-50 karakter olmalı.',
    'currentPassword': 'Mevcut şifren hatalı.',
    'newPassword': 'Şifre en az 8 karakter olmalı; bir harf ve bir rakam içermeli; mevcut şifreden farklı olmalı.',
    'token': 'Bu bağlantı geçersiz ya da süresi dolmuş.',
    'body': 'Yorum 1-5000 karakter olmalı.',
    'name': 'Liste adı 1-80 karakter olmalı.',
    'description': 'Açıklama en fazla 300 karakter olabilir.',
    'rating': 'Puan 1 ile 10 arasında olmalı.',
  };

  /// The API's message for text its content filter refuses; the one place the app relies on a server text.
  static const _refused = 'This text contains language that is not allowed.';

  /// [messages] overrides the copy for this call, by status code (int) or invalid field (String).
  dynamic _decode(HttpResponseData res, [Map<Object, String> messages = const {}]) {
    final Object? payload;
    try {
      payload = res.body.isEmpty ? null : jsonDecode(res.body);
    } on FormatException {
      throw ApiException(ApiErrorKind.server, 'Sunucudan beklenmeyen bir yanıt geldi (${res.status}).');
    }
    if (res.status >= 200 && res.status < 300) return payload;
    final problem = payload is Map<String, dynamic> ? payload : const <String, dynamic>{};
    final override = messages[res.status];
    throw switch (res.status) {
      400 => _invalid(problem, messages, override),
      422 => ApiException(ApiErrorKind.validation, override ?? 'Bu işlem yapılamıyor.'),
      401 => ApiException(ApiErrorKind.invalidCredentials, override),
      403 => ApiException(ApiErrorKind.server, override ?? 'Bu işlem için yetkin yok.'),
      404 => ApiException(ApiErrorKind.notFound, override),
      409 => ApiException(ApiErrorKind.conflict, override ?? 'Bu kayıt başka bir yerde değişti. Yenileyip tekrar dene.'),
      429 => ApiException(ApiErrorKind.rateLimited, _retryMessage(res.header('retry-after'))),
      _ => ApiException(ApiErrorKind.server, 'Sunucu şu an yanıt veremiyor (${res.status}). Biraz sonra tekrar dene.'),
    };
  }

  static ApiException _invalid(Map<String, dynamic> problem, Map<Object, String> messages, String? override) {
    final errors = problem['errors'];
    if (errors is Map) {
      for (final field in errors.keys.whereType<String>()) {
        final reasons = errors[field];
        if (reasons is List && reasons.contains(_refused)) {
          return ApiException(ApiErrorKind.validation, 'Topluluk kurallarına uymayan bir ifade var. Düzeltip tekrar dene.', field);
        }
        final text = messages[field] ?? _fieldMessages[field];
        if (text != null) return ApiException(ApiErrorKind.validation, override ?? text, field);
      }
    }
    return ApiException(ApiErrorKind.validation, override ?? 'Bilgileri kontrol et.');
  }

  static String _retryMessage(String? retryAfter) {
    final seconds = int.tryParse(retryAfter?.trim() ?? '');
    if (seconds == null) return 'Çok fazla deneme yapıldı. Biraz sonra tekrar dene.';
    final minutes = (seconds / 60).ceil();
    return seconds < 60
        ? 'Çok fazla deneme yapıldı. $seconds saniye sonra tekrar dene.'
        : 'Çok fazla deneme yapıldı. $minutes dakika sonra tekrar dene.';
  }

  Future<PageOf<T>> _page<T>(String path, Map<String, Object?> query, int page, int pageSize, T Function(Map<String, dynamic>) map) async {
    final j = await _call('GET', path, query: {...query, 'page': page, 'pageSize': pageSize}) as Map<String, dynamic>;
    return _pageOf(j, map);
  }

  static PageOf<T> _pageOf<T>(Map<String, dynamic> j, T Function(Map<String, dynamic>) map) => PageOf(
    [for (final i in (j['items'] as List).cast<Map<String, dynamic>>()) map(i)],
    page: j['page'] as int,
    totalCount: j['totalCount'] as int,
    hasMore: j['hasMore'] as bool,
  );

  // ---- mapping ---------------------------------------------------------------------------------------------------

  static SessionUser _sessionUser(Map<String, dynamic> j) => SessionUser(
    id: j['id'] as String,
    email: j['email'] as String,
    displayName: j['displayName'] as String,
    onboardingCompleted: j['onboardingCompleted'] as bool,
  );

  static MediaSummary _media(Object? j) => MediaSummary.fromJson(j as Map<String, dynamic>);

  /// `{ media, matchPercent }` rows. The percentage is personal and present for signed-in requests (all of this
  /// app's); a missing one shows as 0 rather than failing the screen.
  static Recommended _recommended(Map<String, dynamic> j) =>
      Recommended(_media(j['media']), Match.percentOnly((j['matchPercent'] as int?) ?? 0), overview: j['overview'] as String?);

  static MatchConfidence _confidence(String? v) => switch (v) {
    'Low' => MatchConfidence.low,
    'Medium' => MatchConfidence.medium,
    'High' => MatchConfidence.high,
    _ => MatchConfidence.none,
  };

  static RecommendationReason _reason(Map<String, dynamic> j) => RecommendationReason(
    switch (j['kind']) {
      'TasteMatch' => ReasonKind.tasteMatch,
      'Exploration' => ReasonKind.exploration,
      'HighlyRated' => ReasonKind.highlyRated,
      'BecauseYouLiked' => ReasonKind.becauseYouLiked,
      _ => ReasonKind.popular,
    },
    genres: (j['genres'] as List? ?? const []).cast<String>(),
    similarTitle: j['similarTitle'] as String?,
    likedTitles: (j['likedTitles'] as List? ?? const []).cast<String>(),
  );

  static Match _fullMatch(int percent, Object? confidence, Object? reason) =>
      Match(percent, _confidence(confidence as String?), _reason(reason as Map<String, dynamic>));

  static InteractionState _state(Map<String, dynamic>? j) => j == null
      ? InteractionState.empty
      : InteractionState(
          isWatched: j['isWatched'] as bool,
          inWatchlist: j['inWatchlist'] as bool,
          reaction: switch (j['reaction']) {
            'Like' => Reaction.like,
            'Dislike' => Reaction.dislike,
            _ => Reaction.none,
          },
          rating: j['rating'] as int?,
        );

  static DateTime? _date(Object? v) => v is String ? DateTime.tryParse(v)?.toLocal() : null;

  static LibraryCounts _counts(Map<String, dynamic> j) =>
      LibraryCounts(watchlist: j['watchlist'] as int, watched: j['watched'] as int, liked: j['liked'] as int, loved: j['loved'] as int);

  static ListSummary _list(Map<String, dynamic> j) => ListSummary(
    id: j['id'] as String,
    name: j['name'] as String,
    description: j['description'] as String?,
    itemCount: j['itemCount'] as int,
    previewPosters: (j['previewPosters'] as List).cast<String>(),
    updatedAt: _date(j['updatedAtUtc']) ?? DateTime.now(),
    containsMedia: j['containsMedia'] as bool?,
    isPublic: j['isPublic'] as bool? ?? false,
  );

  static Review _review(Map<String, dynamic> j, {bool? isMine}) {
    final author = j['author'] as Map<String, dynamic>?;
    return Review(
      id: j['id'] as String,
      mediaId: j['mediaId'] as String,
      authorId: author?['id'] as String? ?? '',
      authorName: author?['displayName'] as String? ?? '',
      body: j['body'] as String,
      containsSpoilers: j['containsSpoilers'] as bool,
      spoilerSuspected: j['spoilerSuspected'] as bool? ?? false,
      rating: j['rating'] as int?,
      createdAt: _date(j['createdAtUtc']) ?? DateTime.now(),
      isEdited: j['isEdited'] as bool? ?? false,
      isMine: isMine ?? j['isMine'] as bool? ?? false,
      viewerReported: j['viewerReported'] as bool? ?? false,
      isHidden: j['isHidden'] as bool? ?? false,
    );
  }

  static UserCard _userCard(Map<String, dynamic> j) => UserCard(
    id: j['id'] as String,
    displayName: j['displayName'] as String,
    followerCount: j['followerCount'] as int,
    isFollowing: j['isFollowing'] as bool,
  );

  static TasteStage _stage(Object? v) => switch (v) {
    'Strong' => TasteStage.strong,
    'Forming' => TasteStage.forming,
    _ => TasteStage.starting,
  };

  /// Era bucket keys of the API (FilmDna) with the web's labels.
  static const _eraLabels = {
    'pre-1980': '1980 öncesi',
    '1980-1999': '1980–1999',
    '2000-2009': '2000–2009',
    '2010-2019': '2010–2019',
    '2020': '2020 sonrası',
  };

  /// The web's rule: an era counts as the favourite only when it holds at least 45 % of the signals.
  static String? _dominantEra(List<dynamic>? buckets) {
    if (buckets == null || buckets.isEmpty) return null;
    final top = buckets.cast<Map<String, dynamic>>().reduce((a, b) => (b['share'] as num) > (a['share'] as num) ? b : a);
    return (top['share'] as num) >= 0.45 ? _eraLabels[top['key']] : null;
  }

  static const _collectionKeys = {
    'top-rated': ('top-rated', 'En iyi filmler'),
    'hidden-gems': ('hidden-gems', 'Gizli cevherler'),
    'by-genre': ('genres', 'Türe göre'),
    'by-mood': ('moods', 'Ruh Haline Göre'),
    'by-runtime': ('runtime', 'Süreye Göre'),
    'new': ('new', 'Yeni çıkanlar'),
  };

  // ---- auth & account ------------------------------------------------------------------------------------------

  @override
  Future<SessionUser> login(String email, String password) async {
    _forgetSession();
    return _acceptAuth(
      await _anonymous(
        'POST',
        '/auth/login',
        body: {'email': email.trim(), 'password': password},
        messages: const {403: 'Hesabın topluluk kurallarına aykırı kullanım nedeniyle askıya alındı.'},
      ) as Map<String, dynamic>,
    );
  }

  @override
  Future<SessionUser> register(String email, String displayName, String password) async {
    _forgetSession();
    return _acceptAuth(
      await _anonymous(
        'POST',
        '/auth/register',
        body: {'email': email.trim(), 'displayName': displayName.trim(), 'password': password},
        messages: const {409: 'Bu e-posta ile kayıtlı bir hesap zaten var.'},
      ) as Map<String, dynamic>,
    );
  }

  @override
  Future<SessionUser?> restoreSession() async {
    _forgetSession();
    return await _renew() ? _user : null;
  }

  @override
  Future<void> logout() async {
    try {
      await _anonymous('POST', '/auth/logout', withRefreshCookie: true);
    } on ApiException {
      // Signing out on this device never depends on the server answering.
    } finally {
      await tokens.clear();
      _forgetSession();
    }
  }

  @override
  Future<void> forgotPassword(String email) async => _anonymous('POST', '/auth/forgot-password', body: {'email': email.trim()});

  @override
  Future<void> resetPassword(String token, String newPassword) async => _anonymous(
    'POST',
    '/auth/reset-password',
    body: {'token': token, 'newPassword': newPassword},
    messages: const {'newPassword': 'Şifre en az 8 karakter olmalı; bir harf ve bir rakam içermeli.'},
  );

  @override
  Future<SessionUser> updateDisplayName(String name) async =>
      _user = _sessionUser(await _call('PATCH', '/users/me', body: {'displayName': name.trim()}) as Map<String, dynamic>);

  /// PUT /auth/password reads the refresh cookie (to keep this session), so it goes with the bearer token and cookie.
  @override
  Future<void> changePassword(String current, String next) async {
    final session = _session;
    if (_accessToken == null || _stale) await _renewOrExpire(session);
    final res = await _exchange(
      'PUT',
      _uri('/auth/password'),
      body: {'currentPassword': current, 'newPassword': next},
      bearer: _accessToken,
      refreshCookie: await tokens.read(),
    );
    // A wrong current password is a 400 (validation); 401 here means the session itself was refused.
    if (res.status == 401) _expire(session);
    _decode(res, const {'currentPassword': 'Mevcut şifren hatalı.'});
  }

  @override
  Future<String> exportData() async => const JsonEncoder.withIndent('  ').convert(await _call('GET', '/users/me/export'));

  @override
  Future<void> deleteAccount(String password) async {
    await _call('DELETE', '/users/me', body: {'password': password}, messages: const {'password': 'Şifren hatalı.'});
    await tokens.clear();
    _forgetSession();
  }

  // ---- onboarding & home -----------------------------------------------------------------------------------------

  @override
  Future<List<MediaSummary>> onboardingCatalog() async => [for (final m in await _call('GET', '/onboarding/catalog') as List) _media(m)];

  @override
  Future<void> completeOnboarding(Map<String, OnboardingPreference> selections) async {
    final j = await _call(
      'POST',
      '/onboarding/complete',
      body: {
        'selections': [
          for (final e in selections.entries)
            {
              'mediaId': e.key,
              'preference': switch (e.value) {
                OnboardingPreference.like => 'Like',
                OnboardingPreference.dislike => 'Dislike',
              },
            },
        ],
      },
    );
    _user = _sessionUser(j as Map<String, dynamic>);
  }

  static HomePick _homePick(Map<String, dynamic> j) {
    final r = _recommended(j);
    return HomePick(r.media, r.match, switch (j['source']) {
      'Watchlist' => HomePickSource.watchlist,
      'Taste' => HomePickSource.taste,
      _ => HomePickSource.recommendation,
    });
  }

  /// GET /home has no watchlist row (only the ids of feed titles already in it), so the row comes from
  /// GET /library?view=Watchlist, first page.
  @override
  Future<HomeFeed> homeFeed() async {
    final guest = _user == null && _accessToken == null; // no account: no watchlist to ask for
    final (home, watchlist) = await (
      _call('GET', '/home'),
      guest
          ? Future<dynamic>.value(const <String, dynamic>{'items': <dynamic>[]})
          : _call('GET', '/library', query: {'view': 'Watchlist', 'page': 1, 'pageSize': 12}),
    ).both;
    final j = home as Map<String, dynamic>;
    return HomeFeed(
      today: [for (final m in j['today'] as List? ?? const []) _media(m)],
      featured: [for (final r in j['featured'] as List) _homePick(r as Map<String, dynamic>)],
      recommendations: [for (final r in j['recommendations'] as List) _recommended(r as Map<String, dynamic>)],
      trending: [for (final r in j['trending'] as List) RankedMedia(_media((r as Map<String, dynamic>)['media']), r['rank'] as int)],
      collections: [
        for (final c in (j['collections'] as List).cast<Map<String, dynamic>>())
          if (_collectionKeys[c['key']] case (final key, final label)) DiscoveryCollection(key, label, c['imageUrl'] as String?),
      ],
      watchlist: [for (final i in (watchlist as Map<String, dynamic>)['items'] as List) _media((i as Map<String, dynamic>)['media'])],
      listed: {for (final id in j['inWatchlist'] as List? ?? const []) id as String},
    );
  }

  // ---- catalog & search ------------------------------------------------------------------------------------------

  Future<Map<String, String>> _slugs() async {
    if (_genreSlugs == null) await genreFacets();
    return _genreSlugs!;
  }

  @override
  Future<List<GenreFacet>> genreFacets() async {
    final j = await _call('GET', '/catalog/facets') as Map<String, dynamic>;
    final genres = (j['genres'] as List).cast<Map<String, dynamic>>();
    _genreSlugs = {for (final g in genres) g['label'] as String: g['value'] as String};
    return _facets = [for (final g in genres) (genre: g['label'] as String, count: g['count'] as int)];
  }

  CatalogPage _catalogPage(Map<String, dynamic> j) => CatalogPage(
    [for (final i in j['items'] as List) _recommended(i as Map<String, dynamic>)],
    j['totalCount'] as int,
    facetsGenres: [for (final f in _facets ?? const <GenreFacet>[]) f.genre],
    page: j['page'] as int,
    hasMore: j['hasMore'] as bool,
    personalized: j['personalized'] as bool,
  );

  @override
  Future<CatalogPage> catalog(CatalogQuery q, {int page = 1, int? pageSize}) async {
    final slugs = q.genres.isEmpty && _facets != null ? const <String, String>{} : await _slugs();
    final j = await _call(
      'GET',
      '/catalog',
      query: {
        if (q.type != null) 'type': q.type!.api,
        'genre': [for (final g in q.genres) slugs[g] ?? g],
        if (q.yearFrom != null) 'yearFrom': q.yearFrom,
        'rating': q.minRating,
        'runtimeMax': q.maxRuntime,
        'person': q.personId,
        'collection': q.collection,
        'sort': switch (q.sort) {
          CatalogSort.popularity => 'Popularity',
          CatalogSort.rating => 'Rating',
          CatalogSort.newest => 'Newest',
          CatalogSort.match => 'Match',
        },
        'page': page,
        'pageSize': pageSize ?? 24,
      },
    ) as Map<String, dynamic>;
    return _catalogPage(j);
  }

  @override
  Future<SearchResults> search(String q) async {
    final j = await _call('GET', '/search', query: {'q': q.trim(), 'limit': searchLimit}) as Map<String, dynamic>;
    return SearchResults(
      [for (final i in j['media'] as List) _recommended(i as Map<String, dynamic>)],
      [
        for (final p in (j['people'] as List).cast<Map<String, dynamic>>())
          PersonSummary(p['id'] as String, p['name'] as String, (p['knownFor'] as List).cast<String>()),
      ],
    );
  }

  @override
  Future<CatalogPage> searchTitles(String q, {int page = 1}) async => _catalogPage(
    await _call('GET', '/catalog', query: {'q': q.trim(), 'sort': 'Relevance', 'page': page, 'pageSize': 24}) as Map<String, dynamic>,
  );

  // ---- detail ----------------------------------------------------------------------------------------------------

  @override
  Future<MediaDetail> detail(String id) async {
    final j = await _call('GET', '/media/$id') as Map<String, dynamic>;
    _detailStates[id] = _state(j['userState'] as Map<String, dynamic>?);
    final m = j['match'] as Map<String, dynamic>;
    return MediaDetail.fromJson(j, _fullMatch(m['matchPercent'] as int, m['confidence'], m['reason']));
  }

  @override
  Future<List<Recommended>> similar(String id) async => [
    for (final r in await _call('GET', '/media/$id/similar', query: {'limit': 12}) as List) _recommended(r as Map<String, dynamic>),
  ];

  @override
  Future<Trailer?> trailer(String id) async {
    final j = await _call('GET', '/media/$id/trailer') as Map<String, dynamic>;
    final key = j['youTubeKey'] as String?;
    if (j['status'] != 'Available' || !Trailer.isValidKey(key)) return null;
    return Trailer(key!, name: j['name'] as String?, language: j['language'] as String?);
  }

  @override
  Future<PersonDetail> person(String id) async => PersonDetail.fromJson(await _call('GET', '/people/$id') as Map<String, dynamic>);

  @override
  Future<Availability> availability(String id) async {
    final j = await _call('GET', '/media/$id/availability', query: {'country': country}) as Map<String, dynamic>;
    return Availability(
      switch (j['status']) {
        'Available' => AvailabilityStatus.available,
        'NoOffers' => AvailabilityStatus.noOffers,
        'Unavailable' => AvailabilityStatus.unavailable,
        _ => AvailabilityStatus.notConfigured,
      },
      [
        for (final o in (j['offers'] as List).cast<Map<String, dynamic>>())
          if (switch (o['type']) {
                'Subscription' => OfferType.subscription,
                'Free' => OfferType.free,
                'Ads' => OfferType.ads,
                'Rent' => OfferType.rent,
                'Buy' => OfferType.buy,
                _ => null,
              }
              case final type?)
            StreamingOffer(o['service'] as String, type),
      ],
    );
  }

  // ---- interactions & reviews ------------------------------------------------------------------------------------

  /// No endpoint returns one title's state alone; it is part of GET /media/{id}.
  @override
  Future<InteractionState> state(String mediaId) async {
    if (_detailStates[mediaId] case final known?) return known;
    await detail(mediaId);
    return _detailStates[mediaId] ?? InteractionState.empty;
  }

  @override
  Future<InteractionState> interact(String mediaId, InteractionAction action, {required InteractionSource source}) async {
    final j = await _call(
      'POST',
      '/interactions',
      body: {
        'mediaId': mediaId,
        'action': switch (action) {
          InteractionAction.like => 'Like',
          InteractionAction.dislike => 'Dislike',
          InteractionAction.clearReaction => 'ClearReaction',
          InteractionAction.skip => 'Skip',
          InteractionAction.watchlistAdd => 'WatchlistAdd',
          InteractionAction.watchlistRemove => 'WatchlistRemove',
          InteractionAction.watched => 'Watched',
          InteractionAction.unwatched => 'Unwatched',
        },
        'source': source.api,
      },
    );
    return _detailStates[mediaId] = _state(j as Map<String, dynamic>);
  }

  @override
  Future<InteractionState> rate(String mediaId, int? rating) async {
    final j = rating == null
        ? await _call('DELETE', '/media/$mediaId/rating')
        : await _call('PUT', '/media/$mediaId/rating', body: {'rating': rating});
    return _detailStates[mediaId] = _state(j as Map<String, dynamic>);
  }

  @override
  Future<PageOf<Review>> reviews(String mediaId, {int page = 1}) =>
      _page('/media/$mediaId/reviews', const {}, page, PageSizes.reviews, (j) => _review(j));

  @override
  Future<CommunitySummary> community(String mediaId) async {
    final j = await _call('GET', '/media/$mediaId/community') as Map<String, dynamic>;
    return CommunitySummary(
      ratingCount: j['ratingCount'] as int,
      average: (j['average'] as num?)?.toDouble(),
      distribution: (j['distribution'] as List).cast<int>(),
      reviewCount: j['reviewCount'] as int,
      mine: j['mine'] == null ? null : _review(j['mine'] as Map<String, dynamic>, isMine: true),
    );
  }

  @override
  Future<Review> saveReview(String mediaId, String body, bool containsSpoilers, {bool notSpoiler = false}) async => _review(
    await _call(
      'PUT',
      '/media/$mediaId/review',
      body: {'body': body, 'containsSpoilers': containsSpoilers, if (notSpoiler) 'notSpoiler': true},
    ) as Map<String, dynamic>,
  );

  @override
  Future<void> deleteReview(String mediaId) async => _call('DELETE', '/media/$mediaId/review');

  /// The report sheet's labels → the API's ReportReason.
  static const _reportReasons = {'Spoiler işaretlenmemiş': 'Spoiler', 'Hakaret ya da taciz': 'Abuse', 'Spam ya da reklam': 'Spam'};

  @override
  Future<void> reportReview(String reviewId, String reason) async =>
      _call('POST', '/reviews/$reviewId/report', body: {'reason': _reportReasons[reason] ?? 'Other'});

  @override
  Future<PageOf<(Review, MediaSummary)>> myReviews({int page = 1}) => _page(
    '/users/me/reviews',
    const {},
    page,
    PageSizes.myReviews,
    (j) => (
      _review(j, isMine: true),
      MediaSummary(
        id: j['mediaId'] as String,
        type: MediaType.parse(j['type'] as String),
        title: j['title'] as String,
        year: j['year'] as int?,
        posterSmallUrl: j['posterSmallUrl'] as String?,
      ),
    ),
  );

  // ---- swipe, tonight, trends --------------------------------------------------------------------------------------

  @override
  Future<SwipeBatch> swipeBatch(int limit, List<String> exclude, SwipeTypeFilter type) async {
    final j = await _call(
      'GET',
      '/swipe',
      query: {
        'limit': limit,
        'exclude': exclude,
        'type': switch (type) {
          SwipeTypeFilter.movie => 'Movie',
          SwipeTypeFilter.tv => 'TvShow',
          SwipeTypeFilter.all => null,
        },
      },
    ) as Map<String, dynamic>;
    final profile = j['profile'] as Map<String, dynamic>;
    return SwipeBatch(
      [
        for (final c in (j['items'] as List).cast<Map<String, dynamic>>())
          Recommended(
            _media(c['media']),
            _fullMatch(c['matchPercent'] as int, c['confidence'], c['reason']),
            overview: c['overview'] as String?,
          ),
      ],
      j['hasMore'] as bool,
      profile['signalCount'] as int,
      _confidence(profile['confidence'] as String?),
    );
  }

  @override
  Future<TonightDecision> tonight(TonightChoices choices, List<String> exclude, int round) async {
    final j = await _call(
      'POST',
      '/recommendations/tonight',
      body: {
        'mood': choices.mood!.name,
        'type': switch (choices.type!) {
          TonightType.movie => 'Movie',
          TonightType.tv => 'TvShow',
          TonightType.any => 'All',
        },
        'time': switch (choices.time!) {
          TonightTime.short => 'Short',
          TonightTime.medium => 'Medium',
          TonightTime.any => 'Any',
        },
        'genre': null,
        'era': null,
        'exclude': exclude,
        'round': round,
      },
    ) as Map<String, dynamic>;
    TonightPick pick(Map<String, dynamic> p) {
      final reason = p['reason'] as Map<String, dynamic>;
      return TonightPick(
        media: _media(p['media']),
        overview: p['overview'] as String?,
        matchPercent: p['matchPercent'] as int?,
        moodGenres: (reason['moodGenres'] as List).cast<String>(),
        tasteGenres: (reason['tasteGenres'] as List).cast<String>(),
        similarTitle: reason['similarTitle'] as String?,
        fitsTime: reason['fitsTime'] as bool,
        relaxed: [
          for (final r in p['relaxed'] as List)
            switch (r) {
              'Runtime' => Relaxation.runtime,
              'Rewatch' => Relaxation.rewatch,
              'Genre' => Relaxation.genre,
              'Era' => Relaxation.era,
              _ => Relaxation.mood,
            },
        ],
      );
    }

    return TonightDecision(
      switch (j['status']) {
        'Decided' => TonightStatus.decided,
        'Exhausted' => TonightStatus.exhausted,
        _ => TonightStatus.empty,
      },
      j['primary'] == null ? null : pick(j['primary'] as Map<String, dynamic>),
      [for (final a in j['alternatives'] as List) pick(a as Map<String, dynamic>)],
      canReroll: j['canReroll'] as bool,
    );
  }

  @override
  Future<TrendPage> trends(TrendWindow window, MediaType? type) async {
    final j = await _call(
      'GET',
      '/trends',
      query: {'window': window == TrendWindow.day ? 'Day' : 'Week', 'type': type?.api ?? 'All', 'page': 1, 'pageSize': 20},
    ) as Map<String, dynamic>;
    return TrendPage([
      for (final i in (j['items'] as List).cast<Map<String, dynamic>>())
        TrendItem(_media(i['media']), i['rank'] as int, i['matchPercent'] as int?, i['inWatchlist'] as bool),
    ], _date(j['capturedAtUtc']));
  }

  // ---- library & lists -------------------------------------------------------------------------------------------

  static String _view(LibraryView v) => switch (v) {
    LibraryView.watchlist => 'Watchlist',
    LibraryView.watched => 'Watched',
    LibraryView.loved => 'Loved',
    LibraryView.taste => 'Taste',
  };

  @override
  Future<PageOf<LibraryItem>> library(LibraryView view, {MediaType? type, int page = 1}) => _page(
    '/library',
    {'view': _view(view), 'type': type?.api},
    page,
    PageSizes.library,
    (j) => LibraryItem(_media(j['media']), _state(j['state'] as Map<String, dynamic>), _date(j['addedAtUtc']), j['matchPercent'] as int?),
  );

  /// Every library page carries the counts; one item is the cheapest way to read them.
  @override
  Future<LibraryCounts> libraryCounts() async => _counts(
    (await _call('GET', '/library', query: {'view': 'Watchlist', 'page': 1, 'pageSize': 1}) as Map<String, dynamic>)['counts']
        as Map<String, dynamic>,
  );

  @override
  Future<List<ListSummary>> lists({String? membershipFor}) async {
    final j = await _call('GET', '/lists', query: {'mediaId': membershipFor, 'page': 1, 'pageSize': 100}) as Map<String, dynamic>;
    return [for (final l in j['items'] as List) _list(l as Map<String, dynamic>)];
  }

  @override
  Future<ListDetail> listDetail(String id, {int page = 1}) async {
    final j = await _call('GET', '/lists/$id', query: {'page': page, 'pageSize': PageSizes.listItems}) as Map<String, dynamic>;
    return ListDetail(
      _list(j['list'] as Map<String, dynamic>),
      _pageOf(j, (i) => ListItem(_media(i['media']), _date(i['addedAtUtc']) ?? DateTime.now(), i['matchPercent'] as int?)),
    );
  }

  @override
  Future<ListSummary> createList(String name, String? description, {bool? isPublic}) async => _list(
    await _call('POST', '/lists', body: {'name': name, 'description': description, 'isPublic': ?isPublic}, messages: _listMessages)
        as Map<String, dynamic>,
  );

  static const _listMessages = <Object, String>{409: 'Bu adda bir listen zaten var.', 422: 'Liste sınırına ulaştın.'};

  @override
  Future<ListSummary> updateList(String id, String name, String? description, {bool? isPublic}) async => _list(
    await _call('PUT', '/lists/$id', body: {'name': name, 'description': description, 'isPublic': ?isPublic}, messages: _listMessages)
        as Map<String, dynamic>,
  );

  @override
  Future<PageOf<FeedItem>> feed({int page = 1}) async {
    final j = await _call('GET', '/feed', query: {'page': page, 'pageSize': 10}) as Map<String, dynamic>;
    return PageOf(
      [
        for (final i in (j['items'] as List).cast<Map<String, dynamic>>())
          FeedItem(
            reviewId: i['reviewId'] as String,
            authorId: (i['author'] as Map<String, dynamic>)['id'] as String,
            authorName: (i['author'] as Map<String, dynamic>)['displayName'] as String,
            mediaId: (i['media'] as Map<String, dynamic>)['id'] as String,
            mediaTitle: (i['media'] as Map<String, dynamic>)['title'] as String,
            mediaYear: (i['media'] as Map<String, dynamic>)['year'] as int?,
            posterSmallUrl: (i['media'] as Map<String, dynamic>)['posterSmallUrl'] as String?,
            body: i['body'] as String,
            bodyTruncated: i['bodyTruncated'] as bool? ?? false,
            containsSpoilers: i['containsSpoilers'] as bool? ?? false,
            rating: i['rating'] as int?,
            createdAt: _date(i['createdAtUtc']) ?? DateTime.now(),
          ),
      ],
      page: j['page'] as int? ?? page,
      totalCount: j['totalCount'] as int,
      hasMore: j['hasMore'] as bool? ?? false,
    );
  }

  @override
  Future<NotificationList> notifications() async {
    final j = await _call('GET', '/notifications') as Map<String, dynamic>;
    return NotificationList([
      for (final n in (j['items'] as List).cast<Map<String, dynamic>>())
        AppNotification(
          kind: n['kind'] == 'FolloweeReview' ? NotificationKind.followeeReview : NotificationKind.newFollower,
          actorId: (n['actor'] as Map<String, dynamic>)['id'] as String,
          actorName: (n['actor'] as Map<String, dynamic>)['displayName'] as String,
          mediaId: (n['media'] as Map<String, dynamic>?)?['id'] as String?,
          mediaTitle: (n['media'] as Map<String, dynamic>?)?['title'] as String?,
          occurredAt: _date(n['occurredAtUtc']) ?? DateTime.now(),
          isUnread: n['isUnread'] as bool? ?? false,
        ),
    ], j['unreadCount'] as int? ?? 0);
  }

  @override
  Future<int> unreadNotifications() async =>
      (await _call('GET', '/notifications/unread-count') as Map<String, dynamic>)['unreadCount'] as int? ?? 0;

  @override
  Future<void> markNotificationsSeen() async => _call('POST', '/notifications/seen');

  @override
  Future<void> deleteList(String id) async => _call('DELETE', '/lists/$id');

  @override
  Future<bool> setListMembership(String listId, String mediaId, bool inList) async =>
      ((await _call(inList ? 'PUT' : 'DELETE', '/lists/$listId/items/$mediaId')) as Map<String, dynamic>)['inList'] as bool;

  // ---- profile & social ------------------------------------------------------------------------------------------

  @override
  Future<Profile> profile() async {
    final j = await _call('GET', '/profile') as Map<String, dynamic>;
    final t = j['taste'] as Map<String, dynamic>;
    final types = t['types'] as Map<String, dynamic>?;
    final ratings = t['ratings'] as Map<String, dynamic>?;
    return Profile(
      displayName: j['displayName'] as String,
      email: _user?.email ?? '',
      memberSince: _date(j['memberSinceUtc']) ?? DateTime.now(),
      counts: _counts(j['counts'] as Map<String, dynamic>),
      taste: Taste(
        stage: _stage(t['stage']),
        positiveCount: t['positiveCount'] as int,
        topGenres: [
          for (final g in (t['topGenres'] as List).cast<Map<String, dynamic>>())
            GenreShare(g['name'] as String, (g['share'] as num).toDouble()),
        ],
        lessPreferred: [for (final g in (t['lessPreferred'] as List).cast<Map<String, dynamic>>()) g['name'] as String],
        movieShare: (types?['movie'] as num?)?.toDouble(),
        favoriteEra: _dominantEra(t['eras'] as List?),
        ratedCount: ratings?['ratedCount'] as int? ?? 0,
        averageRating: (ratings?['averageRating'] as num?)?.toDouble(),
        representative: [for (final m in t['representative'] as List) _media(m)],
      ),
    );
  }

  @override
  Future<PageOf<UserCard>> searchUsers(String q, {int page = 1}) => _page('/users', {'q': q.trim()}, page, PageSizes.userSearch, _userCard);

  @override
  Future<FollowingPage> following({int page = 1}) async {
    final j = await _call('GET', '/users/me/following', query: {'page': page, 'pageSize': PageSizes.following}) as Map<String, dynamic>;
    return FollowingPage(_pageOf(j, _userCard), j['followerCount'] as int, j['followingCount'] as int);
  }

  @override
  Future<PublicProfile> publicProfile(String id) async {
    final j = await _call('GET', '/users/$id') as Map<String, dynamic>;
    final t = j['taste'] as Map<String, dynamic>?;
    final types = t?['types'] as Map<String, dynamic>?;
    return PublicProfile(
      id: j['id'] as String,
      displayName: j['displayName'] as String,
      followerCount: j['followerCount'] as int,
      followingCount: j['followingCount'] as int,
      isFollowing: j['isFollowing'] as bool,
      isSelf: j['isSelf'] as bool,
      isBlocked: j['isBlocked'] as bool? ?? false,
      taste: t == null
          ? null
          : Taste(
              stage: _stage(t['stage']),
              positiveCount: 0,
              topGenres: [
                for (final g in (t['topGenres'] as List).cast<Map<String, dynamic>>())
                  GenreShare(g['name'] as String, (g['share'] as num).toDouble()),
              ],
              lessPreferred: const [],
              movieShare: (types?['movie'] as num?)?.toDouble(),
              favoriteEra: _eraLabels[t['favoriteEra']],
              representative: const [],
            ),
    );
  }

  @override
  Future<bool> setFollow(String userId, bool follow) async =>
      ((await _call(follow ? 'PUT' : 'DELETE', '/users/$userId/follow')) as Map<String, dynamic>)['isFollowing'] as bool;

  @override
  Future<List<BlockedUser>> blockedUsers() async => [
    for (final j in (await _call('GET', '/users/me/blocked') as List).cast<Map<String, dynamic>>())
      BlockedUser(j['id'] as String, j['displayName'] as String),
  ];

  @override
  Future<void> blockUser(String userId) async => _call('PUT', '/users/$userId/block');

  @override
  Future<void> unblockUser(String userId) async => _call('DELETE', '/users/$userId/block');

  @override
  Future<void> reportMember(String userId, String reason) async =>
      _call('POST', '/users/$userId/report', body: {'reason': _reportReasons[reason] ?? 'Other'});
}

extension<A, B> on (Future<A>, Future<B>) {
  /// Both at once. Unlike `wait`, the first failure comes as itself, so the screens can tell "offline" from the rest.
  Future<(A, B)> get both async {
    try {
      return await wait;
    } on ParallelWaitError<(A?, B?), (AsyncError?, AsyncError?)> catch (e) {
      final first = (e.errors.$1 ?? e.errors.$2)!;
      Error.throwWithStackTrace(first.error, first.stackTrace);
    }
  }
}
