import 'dart:async';
import 'dart:math' as math;
import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:flutter/painting.dart';
import 'package:flutter/services.dart';

import 'artwork_store.dart';

/// Where the subject of a picture is, from 0 (left edge) to 1 (right edge), and the picture's width over its height.
class StillFocus {
  const StillFocus(this.x, this.aspect);
  static const middle = StillFocus(0.5, 16 / 9);

  final double x;
  final double aspect;

  /// How `BoxFit.cover` must be aligned in a box [boxAspect] wide per height for the subject to stand in its middle, or
  /// as close to it as the picture's edge allows.
  Alignment alignmentIn(double boxAspect) {
    final hidden = 1 - boxAspect / aspect;
    return hidden <= 0 ? Alignment.center : Alignment(((x - 0.5) / (hidden / 2)).clamp(-1.0, 1.0), 0);
  }

  static const _channel = MethodChannel('cinematch/pictures');
  static final _known = <String, StillFocus>{};
  static final _coming = <String, Future<StillFocus>>{};

  /// What [of] already found for this picture.
  static StillFocus? known(String url) => _known[url];

  /// Never fails: a picture that cannot be read stays in the middle.
  static Future<StillFocus> of(String url) => _coming[url] ??= _find(url).then(
    (f) => _known[url] = f,
    onError: (Object _) {
      _coming.remove(url);
      return middle;
    },
  );

  static Future<StillFocus> _find(String url) async {
    final bytes = await ArtworkStore.shared.load(url);
    var aspect = middle.aspect;
    const width = 96, height = 54;
    final codec = await ui.instantiateImageCodecWithSize(
      await ui.ImmutableBuffer.fromUint8List(bytes),
      getTargetSize: (w, h) {
        aspect = w / h;
        return const ui.TargetImageSize(width: width, height: height);
      },
    );
    final image = (await codec.getNextFrame()).image;
    final pixels = await image.toByteData();
    image.dispose();
    codec.dispose();
    // A poster is composed around its middle already.
    if (aspect < 1.2 || pixels == null) return StillFocus(0.5, aspect);
    return StillFocus(faceFocus(await _faces(bytes)) ?? detailFocus(pixels.buffer.asUint8List(), width, height), aspect);
  }

  /// The device's own face detection (Vision on iOS, `FaceDetector` on Android): left, width and height of each face as
  /// shares of the picture. Nothing leaves the phone.
  static Future<List<Face>> _faces(Uint8List bytes) async {
    try {
      final found = await _channel.invokeListMethod<double>('faces', bytes).timeout(const Duration(milliseconds: 1500));
      return [for (var i = 0; i + 2 < (found?.length ?? 0); i += 3) (left: found![i], width: found[i + 1], height: found[i + 2])];
    } on Exception {
      return const [];
    }
  }
}

typedef Face = ({double left, double width, double height});

/// A phone shows about a quarter of a 16:9 still's width.
const _window = 0.26;

/// The middle of the biggest face and of the others that fit beside it in the [window]; null without a face.
double? faceFocus(List<Face> faces, {double window = _window}) {
  if (faces.isEmpty) return null;
  double area(Face f) => f.width * f.height;
  double middle(Face f) => f.left + f.width / 2;
  final lead = faces.reduce((a, b) => area(b) > area(a) ? b : a);
  var from = lead.left, to = lead.left + lead.width;
  final others = [
    for (final f in faces)
      if (f != lead && area(f) > area(lead) * 0.3) f,
  ]..sort((a, b) => (middle(a) - middle(lead)).abs().compareTo((middle(b) - middle(lead)).abs()));
  for (final f in others) {
    final a = math.min(from, f.left), b = math.max(to, f.left + f.width);
    if (b - a <= window * 0.92) (from, to) = (a, b);
  }
  return (from + to) / 2;
}

/// The subject of a wide still without faces, when only [window] of its width will show.
///
/// Weighs every column by detail, by how much it stands out from the picture's own average colour and by skin tones, then
/// takes the best stretch as wide as the window. Without a clear winner it stays in the middle.
double detailFocus(Uint8List rgba, int width, int height, {double window = _window}) {
  final n = width * height;
  if (n == 0 || rgba.length < n * 4) return 0.5;
  final luma = Float64List(n);
  var red = 0.0, green = 0.0, blue = 0.0;
  for (var i = 0; i < n; i++) {
    final r = rgba[i * 4] / 255, g = rgba[i * 4 + 1] / 255, b = rgba[i * 4 + 2] / 255;
    luma[i] = 0.3 * r + 0.59 * g + 0.11 * b;
    red += r;
    green += g;
    blue += b;
  }
  red /= n;
  green /= n;
  blue /= n;

  final detail = Float64List(width), odd = Float64List(width), skin = Float64List(width);
  var skinned = 0;
  for (var y = 0; y < height; y++) {
    // Faces sit in the upper part; the lower part lies under the title and the buttons anyway.
    final weight = 1.15 - 0.45 * y / height;
    for (var x = 0; x < width; x++) {
      final i = y * width + x;
      final r = rgba[i * 4] / 255, g = rgba[i * 4 + 1] / 255, b = rgba[i * 4 + 2] / 255;
      final edge = (x == 0 ? 0 : (luma[i] - luma[i - 1]).abs()) + (y == 0 ? 0 : (luma[i] - luma[i - width]).abs());
      final d = edge * weight;
      detail[x] += d;
      odd[x] += d * math.sqrt((r - red) * (r - red) + (g - green) * (g - green) + (b - blue) * (b - blue));
      final ratio = r / (g + 1e-6);
      if (r > 0.25 && g > b * 0.95 && r - b > 0.08 && r - b < 0.45 && ratio > 1.08 && ratio < 1.9) {
        skin[x] += d;
        skinned++;
      }
    }
  }

  final columns = Float64List(width);
  void add(Float64List from, double share) {
    final sum = from.fold(0.0, (a, b) => a + b);
    if (sum <= 0) return;
    for (var x = 0; x < width; x++) {
      columns[x] += share * from[x] / sum;
    }
  }

  add(detail, 1);
  add(odd, 0.6);
  add(skin, 0.8 * math.min(1, skinned / n * 8));

  final span = math.max(1, (window * width).round());
  if (span >= width) return 0.5;
  double score(int at) {
    var sum = 0.0;
    for (var x = at; x < at + span; x++) {
      sum += columns[x];
    }
    // Between equals, the middle.
    return sum * (1 - 0.7 * ((at + span / 2) / width - 0.5).abs());
  }

  final middle = score((width - span) ~/ 2);
  var best = 0, top = -1.0;
  for (var at = 0; at <= width - span; at++) {
    final s = score(at);
    if (s > top) (best, top) = (at, s);
  }
  if (top <= middle * 1.12) return 0.5;
  // The window may hold the subject off-centre: settle on its centre of weight.
  var mass = 0.0, moment = 0.0;
  for (var x = best; x < best + span; x++) {
    mass += columns[x];
    moment += columns[x] * (x + 0.5);
  }
  return mass <= 0 ? 0.5 : moment / mass / width;
}
