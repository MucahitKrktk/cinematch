import 'dart:io';

import 'package:cinematch_mobile/core/artwork_store.dart';
import 'package:flutter/painting.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  late HttpServer server;
  late Directory folder;
  var asked = 0;

  setUp(() async {
    HttpOverrides.global = null;
    asked = 0;
    folder = await Directory.systemTemp.createTemp('artwork_test');
    server = await HttpServer.bind(InternetAddress.loopbackIPv4, 0);
    server.listen((r) {
      asked++;
      if (r.uri.path.contains('missing')) {
        r.response.statusCode = 404;
      } else {
        r.response.add(List.filled(1000, 7));
      }
      r.response.close();
    });
  });
  tearDown(() async {
    await server.close(force: true);
    await folder.delete(recursive: true);
  });

  String url(String name) => 'http://127.0.0.1:${server.port}/t/p/w780/$name.jpg';

  Future<void> kept(ArtworkStore store, String name) async {
    for (var i = 0; i < 100 && await store.read(url(name)) == null; i++) {
      await Future<void>.delayed(const Duration(milliseconds: 10));
    }
  }

  test('a picture is downloaded once, also across launches', () async {
    final first = ArtworkStore(folder);
    expect(await first.load(url('a')), hasLength(1000));
    await kept(first, 'a');
    expect(await ArtworkStore(folder).load(url('a')), hasLength(1000));
    expect(asked, 1);
  });

  test('two askers at once share one download, and a failed one can be tried again', () async {
    final store = ArtworkStore(folder);
    await Future.wait([store.load(url('a')), store.load(url('a'))]);
    expect(asked, 1);
    for (var i = 0; i < 2; i++) {
      await expectLater(store.load(url('missing')), throwsA(isA<NetworkImageLoadException>()));
    }
    expect(asked, 3);
  });

  test('a failed download is reported and not kept', () async {
    final store = ArtworkStore(folder);
    await expectLater(store.load(url('missing')), throwsA(isA<NetworkImageLoadException>()));
    expect(await store.read(url('missing')), isNull);
  });

  test('the pictures not shown for longest make room', () async {
    final store = ArtworkStore(folder, limit: 2500);
    for (final name in ['old', 'new', 'newest']) {
      await store.load(url(name));
      await kept(store, name);
      await Future<void>.delayed(const Duration(milliseconds: 1100)); // file times may only count seconds
    }
    await store.trim();
    expect(await store.read(url('old')), isNull);
    expect(await store.read(url('new')), isNotNull);
    expect(await store.read(url('newest')), isNotNull);
  });
}
