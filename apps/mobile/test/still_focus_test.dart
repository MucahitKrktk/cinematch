import 'dart:typed_data';

import 'package:cinematch_mobile/core/still_focus.dart';
import 'package:flutter/painting.dart';
import 'package:flutter_test/flutter_test.dart';

/// A plain grey still with a finely striped red figure from [from] to [to].
Uint8List _still(double from, double to) {
  final out = Uint8List(96 * 54 * 4);
  for (var i = 0; i < 96 * 54; i++) {
    final x = (i % 96) / 96;
    final c = x >= from && x < to ? (i.isEven ? const [200, 40, 40] : const [90, 10, 10]) : const [60, 60, 64];
    out.setAll(i * 4, [...c, 255]);
  }
  return out;
}

void main() {
  test('a subject at the side is found, one in the middle or none at all leaves the still centred', () {
    expect(detailFocus(_still(0.72, 0.88), 96, 54), closeTo(0.8, 0.03));
    expect(detailFocus(_still(0.08, 0.22), 96, 54), closeTo(0.15, 0.03));
    expect(detailFocus(_still(0.42, 0.58), 96, 54), 0.5);
    expect(detailFocus(_still(0, 0), 96, 54), 0.5);
  });

  test('the biggest face leads; others count only while they fit beside it', () {
    const lead = (left: 0.70, width: 0.10, height: 0.2);
    expect(faceFocus(const []), isNull);
    expect(faceFocus(const [(left: 0.1, width: 0.03, height: 0.05), lead]), closeTo(0.75, 0.001));
    expect(faceFocus(const [lead, (left: 0.60, width: 0.08, height: 0.16)]), closeTo(0.70, 0.001));
    expect(faceFocus(const [lead, (left: 0.10, width: 0.09, height: 0.19)]), closeTo(0.75, 0.001));
  });

  test('the subject stands in the middle of the box, or the picture stops at its edge', () {
    const box = 393 / 852;

    /// Where in the box (0–1) the subject ends up.
    double shown(StillFocus f) {
      final visible = box / f.aspect;
      final left = (1 - visible) * (f.alignmentIn(box).x + 1) / 2;
      return (f.x - left) / visible;
    }

    expect(shown(const StillFocus(0.61, 16 / 9)), closeTo(0.5, 0.001));
    expect(shown(const StillFocus(0.5, 16 / 9)), closeTo(0.5, 0.001));
    expect(const StillFocus(0.97, 16 / 9).alignmentIn(box), Alignment.centerRight);
    expect(const StillFocus(0.9, 2 / 3).alignmentIn(1), Alignment.center);
  });
}
