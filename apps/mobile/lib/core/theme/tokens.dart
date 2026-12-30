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
    required this.solid,
    required this.onSolid,
    required this.panel,
    required this.panelOn,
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

  /// The one filled control of a view and what is written on it: white on dark, black on light.
  final Color solid;
  final Color onSolid;

  /// Cards, chips and fields that lie on a page: they let the film's light through instead of punching a dark hole in it.
  final Color panel;

  /// The chosen part of a [panel] (a segment).
  final Color panelOn;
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
    fg: Color(0xFFF5F5F7),
    fgMuted: Color(0xFFA9A9AF),
    fgSubtle: Color(0xFF8E8E94),
    emphasis: Color(0xFFC9C9CF),
    solid: Color(0xFFFFFFFF),
    onSolid: Color(0xFF111113),
    panel: Color(0x12FFFFFF), // white 7%
    panelOn: Color(0x24FFFFFF),
    overlayHover: Color(0x0BFFFFFF),
    overlayActive: Color(0x13FFFFFF),
    glass: Color(0x9E121317), // #121317 @ 62%
    isDark: true,
  );

  static const light = CmColors(
    canvas: Color(0xFFF5F5F7),
    sidebar: Color(0xFFEFEFF2),
    surface: Color(0xFFFFFFFF),
    surfaceRaised: Color(0xFFF9F9FB),
    line: Color(0x14111113),
    lineStrong: Color(0x26111113),
    fg: Color(0xFF1C1C1E),
    fgMuted: Color(0xFF5B5B61),
    fgSubtle: Color(0xFF6C6C72),
    emphasis: Color(0xFF4A4A50),
    solid: Color(0xFF1C1C1E),
    onSolid: Color(0xFFFFFFFF),
    panel: Color(0xB3FFFFFF), // white 70%
    panelOn: Color(0xFFFFFFFF),
    overlayHover: Color(0x0A111113),
    overlayActive: Color(0x12111113),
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
  static const mediaFg = Color(0xFFFFFFFF);
  static const mediaMuted = Color(0xD0FFFFFF);
  static const mediaScrim = Color(0xFF08090B);
  static const mediaEmphasis = Color(0xFFFFFFFF);

  /// The filled control over artwork, in both themes, and its ink.
  static const white = Color(0xFFFFFFFF);
  static const ink = Color(0xFF111113);

  /// The mark's own colour, as drawn in the launcher icon and the native launch screens.
  static const brand = Color(0xFFF3E9DA);
  static const match = Color(0xFF6FDC9C);
  static const star = Color(0xFFF4B740);
  static const like = Color(0xFF3FBF7F);
  static const dislike = Color(0xFFE5484D);
  static const watchlist = Color(0xFF4C8DFF);

  /// The swipe verdicts, as on any deck of cards: green yes, red no, blue for later.
  static const yes = Color(0xFF14A35A);
  static const no = Color(0xFFF23F4C);
  static const later = Color(0xFF2F7CF6);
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
  static const card = 16.0;
  static const control = 14.0;
  static const sheet = 30.0;
  static const nav = 18.0;
  static const poster = 24.0;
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
