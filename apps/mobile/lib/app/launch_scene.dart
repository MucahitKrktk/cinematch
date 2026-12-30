import 'dart:math' as math;
import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:flutter/material.dart';

import '../core/theme/tokens.dart';

/// The opening, frame by frame: the mark is a projector. Its lamp catches, the ring turns, and the light that escapes
/// through the gap sweeps a dark wall of posters; what it touched keeps glowing for a moment. When the turn is over the
/// lens opens and the app is on the other side.
///
/// Nothing here is a real film: the posters are drawn below, so the scene needs no network and no licence.
class LaunchScenePainter extends CustomPainter {
  LaunchScenePainter({required this.lamp, required this.turn, required this.open}) : super(repaint: Listenable.merge([lamp, turn, open]));

  /// 0–1: the lamp catching.
  final Animation<double> lamp;

  /// In whole turns of the ring; whole numbers point the gap to the right, as in the mark.
  final Animation<double> turn;

  /// 0–1: the lens opening onto the app.
  final Animation<double> open;

  /// Half of the gap in the ring, which is also half of the beam.
  static const _halfBeam = 0.51;
  static const _warm = Color(0xFFFFF3DF);

  static final _wall = _PosterWall();
  static final _dust = () {
    final r = math.Random(7);
    return [
      for (var i = 0; i < 70; i++)
        (angle: r.nextDouble() * 2 * math.pi, far: 0.14 + r.nextDouble() * 0.86, size: 0.5 + r.nextDouble() * 1.3),
    ];
  }();

  /// How far the ring has grown when the lens is fully open.
  static double lensRadius(Size size, double open) => 30 + (size.bottomRight(Offset.zero).distance / 2 + 40) * open;

  @override
  void paint(Canvas canvas, Size size) {
    final center = size.center(Offset.zero);
    final reach = size.bottomRight(Offset.zero).distance / 2 + 20;
    canvas.drawRect(Offset.zero & size, Paint()..color = CmColors.dark.canvas);

    // The lamp stutters twice before it holds.
    final l = lamp.value;
    final light = l <= 0
        ? 0.0
        : (l < 0.22 ? l * 3.2 : (l < 0.36 ? 0.12 : (l < 0.52 ? 0.75 : (l < 0.62 ? 0.3 : (0.3 + (l - 0.62) / 0.38 * 0.7)))));
    final beam = turn.value * 2 * math.pi;
    final o = Curves.easeInCubic.transform(open.value);
    if (light > 0) {
      _paintWall(canvas, size, center, reach, beam, light, o);
      _paintBeam(canvas, center, reach, beam, light * (1 - o));
    }
    _paintMark(canvas, center, beam, light, o, size);
  }

  /// The posters, only where the light is or just was.
  void _paintWall(Canvas canvas, Size size, Offset center, double reach, double beam, double light, double o) {
    final bounds = Offset.zero & size;
    final swept = turn.value.clamp(0.0, 1.0);
    canvas.saveLayer(bounds, Paint());
    canvas
      ..save()
      ..translate(center.dx, center.dy)
      // The wall comes towards the viewer as the lens opens.
      ..scale(1 + 0.06 * swept + 0.5 * o);
    _wall.paint(canvas, size);
    canvas.restore();

    // Behind the beam the glow dies away over most of a turn; ahead of it there is only dark.
    const tail = 1.75 * math.pi;
    final lit = math.min(tail, turn.value * 2 * math.pi + _halfBeam * 2);
    // As the turn ends the house lights come up: for a moment the whole wall is there.
    final house = Curves.easeInOut.transform((((swept - 0.86) / 0.14) * 0.45 + open.value * 1.6).clamp(0.0, 1.0));
    Color glow(double a) => Colors.white.withValues(alpha: a + (1 - a) * house * 0.92);
    canvas.drawRect(
      bounds,
      Paint()
        ..blendMode = BlendMode.dstIn
        ..shader = ui.Gradient.sweep(
          center,
          [
            glow(0),
            glow(0),
            glow(0.42 * light),
            glow(light),
            glow(light),
            glow(0),
          ],
          [
            0,
            ((tail - lit) / (2 * math.pi)).clamp(0.0, 0.7),
            0.72,
            (tail / (2 * math.pi)) - 0.06,
            (tail / (2 * math.pi)) + 0.045,
            (tail / (2 * math.pi)) + 0.085,
          ],
          TileMode.clamp,
          0,
          2 * math.pi,
          // The front edge of the beam sits at the end of the tail.
          _spin(center, beam + _halfBeam * 0.7 - tail),
        ),
    );
    // Dark around the mark, dim towards the corners.
    canvas.drawRect(
      bounds,
      Paint()
        ..blendMode = BlendMode.dstIn
        ..shader = ui.Gradient.radial(
          center,
          reach,
          [const Color(0x00FFFFFF), const Color(0x22FFFFFF), const Color(0xFFFFFFFF), const Color(0x8CFFFFFF)],
          const [0.13, 0.22, 0.46, 1],
        ),
    );
    canvas.restore();
  }

  void _paintBeam(Canvas canvas, Offset center, double reach, double beam, double light) {
    if (light <= 0) return;
    final bounds = Rect.fromCircle(center: center, radius: reach);
    final cone = Path()
      ..moveTo(center.dx, center.dy)
      ..arcTo(bounds, beam - _halfBeam, 2 * _halfBeam, false)
      ..close();
    canvas.drawPath(
      cone,
      Paint()
        ..blendMode = BlendMode.plus
        ..maskFilter = const MaskFilter.blur(BlurStyle.normal, 14)
        ..shader = ui.Gradient.radial(
          center,
          reach,
          [_warm.withValues(alpha: 0.42 * light), _warm.withValues(alpha: 0.13 * light), _warm.withValues(alpha: 0.03 * light)],
          const [0.08, 0.4, 1],
        ),
    );
    // Dust hangs in the air and shows only in the light.
    for (final d in _dust) {
      final off = (d.angle - beam + 5 * math.pi) % (2 * math.pi) - math.pi;
      final inside = 1 - (off.abs() / _halfBeam);
      if (inside <= 0) continue;
      final at = center + Offset.fromDirection(d.angle + turn.value * 0.14, reach * d.far);
      canvas.drawCircle(at, d.size, Paint()..color = _warm.withValues(alpha: 0.75 * light * math.min(1, inside * 2.2)));
    }
  }

  /// The mark, from the same 32-unit drawing as the logo and the native launch screens; at rest it is pixel for pixel
  /// where they leave it.
  void _paintMark(Canvas canvas, Offset center, double beam, double light, double o, Size size) {
    const unit = 150 / 32;
    final fade = (1 - o * 1.6).clamp(0.0, 1.0);
    if (light > 0 && fade > 0) {
      canvas.drawCircle(
        center,
        64,
        Paint()
          ..blendMode = BlendMode.plus
          ..shader = ui.Gradient.radial(center, 64, [_warm.withValues(alpha: 0.55 * light * fade), const Color(0x00FFF3DF)]),
      );
    }
    final grow = o == 0 ? 1.0 : lensRadius(size, o) / 30 * 0.62 + 0.38;
    canvas
      ..save()
      ..translate(center.dx, center.dy)
      ..scale(unit * grow)
      ..rotate(beam)
      ..translate(-16, -16);
    final ring = Path()
      ..moveTo(26.4, 10.2)
      ..arcToPoint(const Offset(26.4, 21.8), radius: const Radius.circular(12), largeArc: true, clockwise: false);
    canvas.drawPath(
      ring,
      Paint()
        ..color = Cm.brand.withValues(alpha: fade)
        ..style = PaintingStyle.stroke
        ..strokeWidth = 3 / math.sqrt(grow)
        ..strokeCap = StrokeCap.round,
    );
    if (o == 0) canvas.drawCircle(const Offset(16, 16), 5.2, Paint()..color = Color.lerp(Cm.brand, Colors.white, light)!);
    canvas.restore();
  }

  static Float64List _spin(Offset center, double angle) =>
      (Matrix4.translationValues(center.dx, center.dy, 0)
            ..rotateZ(angle)
            ..translateByDouble(-center.dx, -center.dy, 0, 1))
          .storage;

  @override
  bool shouldRepaint(covariant LaunchScenePainter old) => old.lamp != lamp || old.turn != turn || old.open != open;
}

/// Opens the app through the lens: nothing of it, then a growing circle, then all of it without any clip.
class LensClipper extends CustomClipper<Path> {
  LensClipper(this.open) : super(reclip: open);
  final Animation<double> open;

  @override
  Path getClip(Size size) {
    final t = open.value;
    if (t <= 0) return Path();
    if (t >= 1) return Path()..addRect(Offset.zero & size);
    final o = Curves.easeInCubic.transform(t);
    // From the lamp itself (5.2 of the mark's 32 units) outwards.
    return Path()..addOval(
      Rect.fromCircle(center: size.center(Offset.zero), radius: 24 * math.min(1, t * 6) + LaunchScenePainter.lensRadius(size, o) - 30),
    );
  }

  @override
  bool shouldReclip(covariant LensClipper old) => old.open != open;
}

/// A tilted wall of posters for films nobody has made.
class _PosterWall {
  Size? _size;
  ui.Picture? _picture;

  void paint(Canvas canvas, Size size) {
    if (_size != size) {
      _picture?.dispose();
      final recorder = ui.PictureRecorder();
      _draw(Canvas(recorder), size);
      _picture = recorder.endRecording();
      _size = size;
    }
    canvas.drawPicture(_picture!);
  }

  static const _w = 112.0;
  static const _h = 164.0;
  static const _gap = 12.0;

  void _draw(Canvas canvas, Size size) {
    canvas.rotate(-0.16);
    final far = size.bottomRight(Offset.zero).distance / 2 + 40;
    final columns = (far / (_w + _gap)).ceil(), rows = (far / (_h + _gap)).ceil();
    for (var x = -columns; x <= columns; x++) {
      for (var y = -rows; y <= rows; y++) {
        final at = Offset(x * (_w + _gap), y * (_h + _gap) + (x.isOdd ? (_h + _gap) / 2 : 0));
        if (at.distance > far + 60) continue;
        final rect = Rect.fromCenter(center: at, width: _w, height: _h);
        canvas
          ..save()
          ..clipRRect(RRect.fromRectAndRadius(rect, const Radius.circular(14)))
          ..translate(rect.left, rect.top);
        _posters[(x * 5 + y * 3 + 400) % _posters.length](canvas);
        canvas.restore();
      }
    }
  }

  static Paint _p(int color) => Paint()..color = Color(color);
  static void _sky(Canvas c, int top, int bottom) => c.drawRect(
    const Rect.fromLTWH(0, 0, _w, _h),
    Paint()..shader = ui.Gradient.linear(Offset.zero, const Offset(0, _h), [Color(top), Color(bottom)]),
  );
  static Path _poly(List<Offset> points) => Path()..addPolygon(points, true);

  /// Someone standing, seen from far away; [x], [y] is where the feet are.
  static void _figure(Canvas c, double x, double y, double h, int color) => c
    ..drawCircle(Offset(x, y - h * 0.9), h * 0.1, _p(color))
    ..drawPath(
      _poly([Offset(x - h * 0.13, y - h * 0.76), Offset(x + h * 0.13, y - h * 0.76), Offset(x + h * 0.09, y), Offset(x - h * 0.09, y)]),
      _p(color),
    );

  static final _posters = <void Function(Canvas)>[
    // Desert under a low sun.
    (c) {
      _sky(c, 0xFFF2A33A, 0xFFD9542B);
      c
        ..drawCircle(const Offset(62, 66), 34, _p(0xFFFFE2A6))
        ..drawPath(
          Path()
            ..moveTo(0, 112)
            ..quadraticBezierTo(40, 88, _w, 118)
            ..lineTo(_w, _h)
            ..lineTo(0, _h)
            ..close(),
          _p(0xFF7A2A1D),
        )
        ..drawPath(
          Path()
            ..moveTo(0, 140)
            ..quadraticBezierTo(70, 112, _w, 146)
            ..lineTo(_w, _h)
            ..lineTo(0, _h)
            ..close(),
          _p(0xFF45160F),
        );
      _figure(c, 34, 128, 24, 0xFF2A0C08);
    },
    // A lit window in a sleeping block.
    (c) {
      _sky(c, 0xFF0E2A47, 0xFF071423);
      for (var x = 0; x < 4; x++) {
        for (var y = 0; y < 6; y++) {
          final on = x == 2 && y == 2;
          c.drawRect(Rect.fromLTWH(14.0 + x * 22, 16.0 + y * 24, 14, 16), _p(on ? 0xFFFFD36B : 0xFF16395C));
        }
      }
      _figure(c, 65, 80, 13, 0xFF3A2A10);
    },
    // The red room.
    (c) {
      _sky(c, 0xFFC4202E, 0xFF5E0A16);
      for (var i = 0; i < 7; i++) {
        c.drawRect(Rect.fromLTWH(i * 17.0, 0, 7, 122), _p(0x33000000));
      }
      c.drawPath(_poly(const [Offset(0, 122), Offset(_w, 122), Offset(_w, _h), Offset(0, _h)]), _p(0xFFF0E4D2));
      for (var i = 0; i < 5; i++) {
        final x = i * 26.0 - 6;
        c.drawPath(_poly([Offset(x, _h), Offset(x + 13, 122), Offset(x + 26, _h)]), _p(0xFF22070B));
      }
    },
    // Moonrise over the sea.
    (c) {
      _sky(c, 0xFF10243F, 0xFF2D6C86);
      c
        ..drawCircle(const Offset(56, 58), 27, _p(0xFFF4F1E4))
        ..drawRect(const Rect.fromLTWH(0, 102, _w, 62), _p(0xFF0A1A2C));
      for (var i = 0; i < 6; i++) {
        final w = 40.0 - i * 5;
        c.drawRRect(
          RRect.fromRectAndRadius(Rect.fromCenter(center: Offset(56, 109.0 + i * 8), width: w, height: 2.4), const Radius.circular(2)),
          _p(0xCCF4F1E4),
        );
      }
    },
    // One corridor, one way out.
    (c) {
      _sky(c, 0xFF0F5C4E, 0xFF07302A);
      for (var i = 0; i < 5; i++) {
        final d = i * 10.0;
        c.drawRect(
          Rect.fromLTRB(d, d * 1.45, _w - d, _h - d * 1.45),
          Paint()..color = Color.lerp(const Color(0xFF0B473D), const Color(0xFFC8F2D8), i / 4.6)!,
        );
      }
      _figure(c, 56, 104, 30, 0xFF04201B);
    },
    // Two strangers.
    (c) {
      c
        ..drawRect(const Rect.fromLTWH(0, 0, _w / 2, _h), _p(0xFFF3C7C0))
        ..drawRect(const Rect.fromLTWH(_w / 2, 0, _w / 2, _h), _p(0xFF2F4B9B))
        ..drawCircle(const Offset(_w / 2, 78), 30, _p(0xFFF25C54))
        ..drawArc(Rect.fromCircle(center: const Offset(_w / 2, 78), radius: 30), -math.pi / 2, math.pi, true, _p(0xFFFFE8C2));
    },
    // The mountain.
    (c) {
      _sky(c, 0xFFE9D9F2, 0xFF9C86C9);
      c
        ..drawPath(_poly(const [Offset(-10, _h), Offset(58, 48), Offset(126, _h)]), _p(0xFF3B2A63))
        ..drawPath(
          _poly(const [Offset(58, 48), Offset(76, 78), Offset(64, 74), Offset(56, 86), Offset(48, 74), Offset(40, 78)]),
          _p(0xFFFFFFFF),
        )
        ..drawCircle(const Offset(88, 34), 9, _p(0xFFFFB3A0));
    },
    // Being watched.
    (c) {
      _sky(c, 0xFF141414, 0xFF141414);
      for (var i = 6; i > 0; i--) {
        c.drawCircle(const Offset(56, 78), i * 11.0, _p(i.isEven ? 0xFFEDE4D3 : 0xFF141414));
      }
      c.drawCircle(const Offset(56, 78), 7, _p(0xFFE0392F));
    },
    // The last train.
    (c) {
      _sky(c, 0xFF241B4B, 0xFFE4577B);
      c
        ..drawPath(_poly(const [Offset(50, 84), Offset(62, 84), Offset(104, _h), Offset(8, _h)]), _p(0xFF150F2E))
        ..drawPath(_poly(const [Offset(53, 84), Offset(54.4, 84), Offset(34, _h), Offset(28, _h)]), _p(0xFFFFC9A8))
        ..drawPath(_poly(const [Offset(57.6, 84), Offset(59, 84), Offset(84, _h), Offset(78, _h)]), _p(0xFFFFC9A8))
        ..drawCircle(const Offset(56, 80), 8, _p(0xFFFFF1C9));
    },
    // Something in the sky.
    (c) {
      _sky(c, 0xFF03202E, 0xFF0B4F5E);
      c
        ..drawPath(_poly(const [Offset(46, 44), Offset(66, 44), Offset(94, 142), Offset(18, 142)]), _p(0x66C6FFE9))
        ..drawOval(Rect.fromCenter(center: const Offset(56, 42), width: 62, height: 15), _p(0xFFDDF7EC))
        ..drawOval(Rect.fromCenter(center: const Offset(56, 36), width: 28, height: 17), _p(0xFF7ED8C0))
        ..drawRect(const Rect.fromLTWH(0, 142, _w, 22), _p(0xFF02131B));
      _figure(c, 56, 143, 22, 0xFF02131B);
    },
  ];
}
