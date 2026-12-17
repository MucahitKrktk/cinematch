import 'dart:async';
import 'dart:convert';
import 'dart:io';

/// One HTTP exchange, kept as plain data so the API client can be tested without a server.
class HttpRequestData {
  const HttpRequestData(this.method, this.uri, {this.headers = const {}, this.body});
  final String method;
  final Uri uri;
  final Map<String, String> headers;
  final String? body;
}

class HttpResponseData {
  const HttpResponseData(this.status, this.body, {this.headers = const {}});
  final int status;
  final String body;

  /// Lower-case header names; a header may repeat (Set-Cookie).
  final Map<String, List<String>> headers;

  String? header(String name) => headers[name.toLowerCase()]?.first;
}

/// Sends a request; throws [SocketException], [TimeoutException], [HandshakeException] or [HttpException] when the
/// server cannot be reached.
typedef Transport = Future<HttpResponseData> Function(HttpRequestData request);

/// [Transport] over dart:io. Cookies are not managed here: the API client reads and sends the one it needs itself.
Transport ioTransport({Duration timeout = const Duration(seconds: 15)}) {
  final client = HttpClient()
    ..connectionTimeout = const Duration(seconds: 8)
    ..userAgent = 'CineMatch-Mobile';
  return (request) async {
    final req = await client.openUrl(request.method, request.uri).timeout(timeout);
    req.followRedirects = false;
    request.headers.forEach(req.headers.set);
    if (request.body != null) req.add(utf8.encode(request.body!));
    final res = await req.close().timeout(timeout);
    final body = await res.transform(utf8.decoder).join().timeout(timeout);
    final headers = <String, List<String>>{};
    res.headers.forEach((name, values) => headers[name.toLowerCase()] = values);
    return HttpResponseData(res.statusCode, body, headers: headers);
  };
}
