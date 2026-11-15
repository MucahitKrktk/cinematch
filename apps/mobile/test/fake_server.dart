import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:cinematch_mobile/data/http/transport.dart';

/// A scripted stand-in for the CineMatch API: answers by "METHOD /path" and records every request.
class FakeServer {
  final requests = <HttpRequestData>[];
  final Map<String, FutureOr<HttpResponseData> Function(HttpRequestData)> routes = {};
  bool down = false;

  Future<HttpResponseData> call(HttpRequestData r) async {
    requests.add(r);
    if (down) throw const SocketException('Connection refused');
    final route = routes['${r.method} ${r.uri.path.replaceFirst('/api/v1', '')}'];
    if (route == null) return const HttpResponseData(404, '{"title":"Not Found"}');
    return route(r);
  }

  Iterable<HttpRequestData> to(String path) => requests.where((r) => r.uri.path == '/api/v1$path');
}

HttpResponseData json(Object body, {int status = 200, String? setCookie}) => HttpResponseData(
  status,
  jsonEncode(body),
  headers: {
    if (setCookie != null) 'set-cookie': [setCookie],
  },
);

Map<String, Object?> auth(String token, {DateTime? expires}) => {
  'accessToken': token,
  'accessTokenExpiresAtUtc': (expires ?? DateTime.now().toUtc().add(const Duration(minutes: 15))).toIso8601String(),
  'user': {'id': 'u1', 'email': 'deniz@ornek.com', 'displayName': 'Deniz', 'onboardingCompleted': true},
};

Map<String, Object?> media(String id, String title, {String type = 'Movie', List<String> genres = const ['Dram']}) => {
  'id': id,
  'type': type,
  'title': title,
  'year': 2020,
  'runtimeMinutes': 100,
  'posterUrl': null,
  'posterSmallUrl': null,
  'backdropUrl': null,
  'backdropSmallUrl': null,
  'tagline': null,
  'genres': genres,
  'rating': {'source': 'TMDB', 'value': 8.1},
};

const rtCookie = 'cinematch_rt=rt-1; expires=Wed, 01 Jan 2031 00:00:00 GMT; path=/api/v1/auth; samesite=strict; httponly';
