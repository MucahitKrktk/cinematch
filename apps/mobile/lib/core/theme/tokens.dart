import 'package:flutter/material.dart';

/// Design tokens mirrored from apps/web/src/shared/styles/index.css (see docs/DESIGN_SYSTEM.md).
/// Never hard-code colours, durations or radii in widgets; read them from here.
@immutable
class CmColors extends ThemeExtension<CmColors> {
  const CmColors({
    required this.canvas,
    required this.sidebar,
    required this.surface,
    required this.surfaceRaised,
    required this.line,
    required this.lineStrong,
    required this.fg,
    required this.fgMuted,
    required this.fgSubtle,
    required this.emphasis,
    required this.overlayHover,
    required this.overlayActive,
    required this.glass,
    required this.isDark,
  });

  final Color canvas;
  final Color sidebar;
  final Color surface;
  final Color surfaceRaised;
  final Color line;
  final Color lineStrong;
  final Color fg;
  final Color fgMuted;
  final Color fgSubtle;
  final Color emphasis;
  final Color overlayHover;
  final Color overlayActive;
  final Color glass;
  final bool isDark;

  static const dark = CmColors(
    canvas: Color(0xFF0A0B0D),
    sidebar: Color(0xFF0C0D10),
    surface: Color(0xFF131418),
    surfaceRaised: Color(0xFF1B1C21),
    line: Color(0x12FFFFFF), // white 7%
    lineStrong: Color(0x21FFFFFF), // white 13%
    fg: Color(0xFFF3ECE1),
    fgMuted: Color(0xFFA39D94),
    fgSubtle: Color(0xFF8C867E),
    emphasis: Color(0xFFD9C7AD),
    overlayHover: Color(0x0BFFFFFF),
    overlayActive: Color(0x13FFFFFF),
    glass: Color(0x9E121317), // #121317 @ 62%
    isDark: true,
  );

  static const light = CmColors(
    canvas: Color(0xFFF5F2EC),
    sidebar: Color(0xFFEFEBE4),
    surface: Color(0xFFFFFFFF),
    surfaceRaised: Color(0xFFF9F7F3),
    line: Color(0x141C1610),
    lineStrong: Color(0x261C1610),
    fg: Color(0xFF1C1915),
    fgMuted: Color(0xFF5F5850),
    fgSubtle: Color(0xFF706A62),
    emphasis: Color(0xFF7D5F36),
    overlayHover: Color(0x0A1C1610),
    overlayActive: Color(0x121C1610),
    glass: Color(0xB3FFFFFF),
    isDark: false,
  );

  @override
  CmColors copyWith() => this;

  @override
  CmColors lerp(CmColors? other, double t) => t < 0.5 || other == null ? this : other;
}

/// Theme-independent colours: text and controls placed on artwork, and semantic accents.
abstract final class Cm {
  static const mediaFg = Color(0xFFF5EFE6);
  static const mediaMuted = Color(0xFFC9C1B6);
  static const mediaScrim = Color(0xFF08090B);
  static const mediaEmphasis = Color(0xFFD9C7AD);
  static const cream = Color(0xFFF3E9DA);
  static const creamFg = Color(0xFF16130F);
  static const match = Color(0xFF6FDC9C);
  static const matchBg = Color(0x382EA062); // rgb(46 160 98 / .22)
  static const star = Color(0xFFF4B740);
  static const like = Color(0xFF3FBF7F);
  static const dislike = Color(0xFFE5484D);
  static const watchlist = Color(0xFF4C8DFF);
  static const alert = Color(0xFFE5484D);

  /// Dark glass for controls over artwork (web `bg-black/35` + blur).
  static const mediaGlass = Color(0x59000000);
  static const mediaLine = Color(0x33FFFFFF);
}

abstract final class Space {
  static const gutter = 20.0;
  static const section = 40.0;
  static const headerGap = 16.0;
  static const cardGap = 14.0;
}

abstract final class Radii {
  static const card = 10.0;
  static const control = 12.0;
  static const sheet = 22.0;
  static const nav = 18.0;
  static const poster = 18.0;
  static const pill = 999.0;
}

abstract final class Motion {
  static const instant = Duration(milliseconds: 90);
  static const fast = Duration(milliseconds: 160);
  static const base = Duration(milliseconds: 240);
  static const slow = Duration(milliseconds: 420);
  static const page = Duration(milliseconds: 380);
  static const crossfade = Duration(milliseconds: 1100);

  static const standard = Cubic(0.2, 0, 0, 1);
  static const emphasized = Cubic(0.16, 1, 0.3, 1);
  static const exit = Cubic(0.4, 0, 1, 1);

  /// Respects the platform's reduce-motion setting: animations collapse to (almost) nothing.
  static Duration of(BuildContext context, Duration d) => MediaQuery.disableAnimationsOf(context) ? Duration.zero : d;

  static bool reduced(BuildContext context) => MediaQuery.disableAnimationsOf(context);
}

extension CmThemeX on BuildContext {
  CmColors get cm => Theme.of(this).extension<CmColors>()!;
}
