import 'dart:async';
import 'dart:io';
import 'dart:ui' as ui;

import 'package:flutter/foundation.dart';
import 'package:flutter/painting.dart';

/// Pictures kept on the device between launches. Artwork addresses never change their content, so what was downloaded
/// once is simply read again. The folder is the system's own cache: it may be emptied when space runs low.
class ArtworkStore {
  ArtworkStore(this._folder, {this.limit = 200 * 1024 * 1024});

  static final shared = ArtworkStore(Directory('${Directory.systemTemp.path}/artwork'));

  final Directory _folder;

  /// In bytes; [trim] removes the pictures that were not shown for longest until the rest fits.
  final int limit;

  static final _client = HttpClient()..connectionTimeout = const Duration(seconds: 15);

  File _file(String url) => File('${_folder.path}/${Uri.encodeComponent(url.replaceFirst(RegExp('^https?://'), ''))}');

  /// The kept picture, or null.
  Future<Uint8List?> read(String url) async {
    final file = _file(url);
    try {
      final bytes = await file.readAsBytes();
      unawaited(file.setLastModified(DateTime.now()).catchError((_) {}));
      return bytes;
    } on FileSystemException {
      return null;
    }
  }

  /// Downloads on their way: whoever asks for the same picture meanwhile waits for that one.
  final _coming = <String, Future<Uint8List>>{};

  Future<Uint8List> load(String url) async => await read(url) ?? await (_coming[url] ??= _download(url));

  Future<Uint8List> _download(String url) async {
    try {
      final bytes = await _fetch(url);
      unawaited(_keep(url, bytes).whenComplete(() => _coming.remove(url)));
      return bytes;
    } catch (_) {
      unawaited(_coming.remove(url));
      rethrow;
    }
  }

  Future<Uint8List> _fetch(String url) async {
    final uri = Uri.parse(url);
    final response = await (await _client.getUrl(uri)).close();
    if (response.statusCode != HttpStatus.ok) {
      await response.drain<void>();
      throw NetworkImageLoadException(statusCode: response.statusCode, uri: uri);
    }
    return consolidateHttpClientResponseBytes(response);
  }

  /// Written aside and renamed, so a picture is there whole or not at all. No room is no error: it is loaded again.
  Future<void> _keep(String url, Uint8List bytes) async {
    try {
      await _folder.create(recursive: true);
      final part = File('${_file(url).path}.${bytes.hashCode}');
      await part.writeAsBytes(bytes, flush: true);
      await part.rename(_file(url).path);
    } on FileSystemException {
      // The next launch downloads it.
    }
  }

  Future<void> forget(String url) async {
    try {
      await _file(url).delete();
    } on FileSystemException {
      // Not there.
    }
  }

  Future<void> trim() async {
    try {
      final files = [
        await for (final f in _folder.list())
          if (f is File) (file: f, stat: await f.stat()),
      ]..sort((a, b) => b.stat.modified.compareTo(a.stat.modified));
      var total = 0;
      for (final (:file, :stat) in files) {
        total += stat.size;
        if (total > limit) await file.delete();
      }
    } on FileSystemException {
      // Nothing kept yet, or emptied by the system meanwhile.
    }
  }
}

/// `NetworkImage` that keeps what it downloads (see [ArtworkStore]).
@immutable
class ArtworkImage extends ImageProvider<ArtworkImage> {
  const ArtworkImage(this.url);
  final String url;

  @override
  Future<ArtworkImage> obtainKey(ImageConfiguration configuration) => SynchronousFuture(this);

  @override
  ImageStreamCompleter loadImage(ArtworkImage key, ImageDecoderCallback decode) =>
      MultiFrameImageStreamCompleter(codec: _load(decode), scale: 1, debugLabel: url);

  Future<ui.Codec> _load(ImageDecoderCallback decode) async {
    try {
      final bytes = await ArtworkStore.shared.load(url);
      return await decode(await ui.ImmutableBuffer.fromUint8List(bytes));
    } catch (_) {
      // Neither a failed download nor an unreadable file may stand in for the picture next time.
      scheduleMicrotask(() => PaintingBinding.instance.imageCache.evict(this));
      unawaited(ArtworkStore.shared.forget(url));
      rethrow;
    }
  }

  @override
  bool operator ==(Object other) => other is ArtworkImage && other.url == url;

  @override
  int get hashCode => url.hashCode;

  @override
  String toString() => 'ArtworkImage("$url")';
}
