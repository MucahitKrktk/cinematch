import 'dart:math' as math;

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';

/// One type family per platform, the one people already read all day: SF Pro on Apple devices (the system font, so it
/// is never bundled), Inter elsewhere. Hierarchy comes from size and weight only; no second display face.
abstract final class CmType {
  static bool get _apple => defaultTargetPlatform == TargetPlatform.iOS || defaultTargetPlatform == TargetPlatform.macOS;
  static String get sans => _apple ? 'CupertinoSystemText' : 'Inter';
  static String get _large => _apple ? 'CupertinoSystemDisplay' : 'Inter';
  static const _tabular = [FontFeature.tabularFigures()];

  /// Letter spacing for running text: Apple's own tracking for SF at each size, a slight tightening for Inter. Always
  /// set, because an unset one is inherited from Material's loose default.
  static double _track(double size) {
    if (!_apple) return -0.008 * size;
    if (size <= 12) return 0;
    if (size <= 17) return -0.086 * (size - 12);
    return -0.44;
  }

  /// Titles. Sizes in use: 52–40 (the title a screen is about), 34 (page title), 28, 22, 18.
  static TextStyle display(double size, {Color? color, FontWeight? weight}) => TextStyle(
    fontFamily: _large,
    fontSize: size,
    height: 1.1,
    letterSpacing: -0.018 * size,
    fontWeight: weight ?? (_apple ? FontWeight.w700 : FontWeight.w600),
    color: color,
  );

  /// The short line above a headline: sentence case, no tracking.
  static TextStyle eyebrow(Color color) =>
      TextStyle(fontFamily: sans, fontSize: 15, letterSpacing: _track(15), fontWeight: FontWeight.w600, height: 1.3, color: color);

  static TextStyle section(Color color) =>
      TextStyle(fontFamily: _large, fontSize: 21, fontWeight: FontWeight.w600, height: 1.2, letterSpacing: -0.2, color: color);

  static TextStyle cardTitle(Color color) =>
      TextStyle(fontFamily: sans, fontSize: 16.5, letterSpacing: _track(16.5), fontWeight: FontWeight.w600, height: 1.25, color: color);

  static TextStyle body(Color color, {double size = 15, double height = 1.5, FontWeight weight = FontWeight.w400}) =>
      TextStyle(fontFamily: sans, fontSize: size, letterSpacing: _track(size), height: height, fontWeight: weight, color: color);

  static TextStyle label(Color color, {double size = 14.5, FontWeight weight = FontWeight.w500}) =>
      TextStyle(fontFamily: sans, fontSize: size, letterSpacing: _track(size), height: 1.25, fontWeight: weight, color: color);

  static TextStyle meta(Color color, {double size = 13}) =>
      TextStyle(fontFamily: sans, fontSize: size, letterSpacing: _track(size), height: 1.35, color: color, fontFeatures: _tabular);

  static TextStyle number(Color color, {double size = 13, FontWeight weight = FontWeight.w600}) => TextStyle(
    fontFamily: sans,
    fontSize: size,
    letterSpacing: _track(size),
    fontWeight: weight,
    height: 1.2,
    color: color,
    fontFeatures: _tabular,
  );
}

/// Size for the title a whole screen is about: as large as its longest word and its length allow.
double heroSize(String title, {double max = 52}) {
  final longest = title.split(RegExp(r'\s+')).fold(0, (n, w) => math.max(n, w.length));
  final fit = longest > 14
      ? 34.0
      : longest > 11 || title.length > 26
      ? 40.0
      : title.length > 16
      ? 46.0
      : 52.0;
  return math.min(fit, max);
}

/// Turkish upper-casing (i → İ, ı → I) for eyebrows; Dart's toUpperCase is locale-neutral.
String trUpper(String s) => s.replaceAll('i', 'İ').replaceAll('ı', 'I').toUpperCase();

String trLower(String s) => s.replaceAll('I', 'ı').replaceAll('İ', 'i').toLowerCase();

/// For display headings in flowing layouts: the user's full text size, except that no single word is set wider than
/// the line — the screen width less [inset] (the horizontal padding around the heading). Flutter does not hyphenate, so
/// such a word would break inside itself; the heading then takes the size at which its widest word just fits, never
/// below the default size. The size follows the text and the space, not a fixed cap. (The width comes from the screen,
/// not a LayoutBuilder, so headings still work inside intrinsic-size layouts.)
TextScaler wordFitScaler(BuildContext context, List<(String, TextStyle)> parts, {double inset = 40}) {
  final full = MediaQuery.textScalerOf(context);
  final maxWidth = MediaQuery.sizeOf(context).width - inset;
  var fit = double.infinity;
  var fullFactor = 1.0;
  for (final (text, style) in parts) {
    final size = style.fontSize ?? 14;
    fullFactor = math.max(fullFactor, full.scale(size) / size);
    for (final word in text.split(RegExp(r'\s+'))) {
      if (word.isEmpty) continue;
      final painter = TextPainter(
        text: TextSpan(text: word, style: style),
        textDirection: TextDirection.ltr,
        maxLines: 1,
      )..layout();
      if (painter.width > 0) fit = math.min(fit, maxWidth / painter.width);
      painter.dispose();
    }
  }
  if (maxWidth <= 0 || fullFactor <= fit) return full;
  return TextScaler.linear(math.max(1, fit * 0.98));
}

/// Our design choice (not an Apple rule): serif numerals and titles that live inside a fixed-size artwork box (a trend
/// card's rank, the swipe card title, avatar initials, the community score box) grow with the text size up to 1.4×,
/// because that box cannot grow with them. Text in flowing, scrolling layouts is not capped.
TextScaler displayScaler(BuildContext context) => MediaQuery.textScalerOf(context).clamp(maxScaleFactor: 1.4);
