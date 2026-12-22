import 'dart:math' as math;

import 'package:flutter/material.dart';

/// Shared hierarchy with the web: Plus Jakarta Sans for headlines, Inter for everything else.
abstract final class CmType {
  static const sans = 'Inter';
  static const headline = 'PlusJakartaSans';
  static const _tabular = [FontFeature.tabularFigures()];

  /// Headline in Plus Jakarta Sans. Sizes in use: 34 (page title), 28 (title on a card or page), 22, 18; larger only
  /// for a single number. The accent part of a hero differs by colour (`emphasis`), not by style.
  static TextStyle display(double size, {Color? color, FontWeight weight = FontWeight.w700}) => TextStyle(
    fontFamily: headline,
    fontSize: size,
    height: 1.14,
    letterSpacing: -0.016 * size,
    wordSpacing: 0.06 * size,
    fontWeight: weight,
    color: color,
  );

  /// 12px, uppercase, wide tracking (callers upper-case the text with Turkish rules).
  static TextStyle eyebrow(Color color) =>
      TextStyle(fontFamily: sans, fontSize: 12, fontWeight: FontWeight.w500, letterSpacing: 3.2, height: 1.3, color: color);

  static TextStyle section(Color color) =>
      TextStyle(fontFamily: sans, fontSize: 21, fontWeight: FontWeight.w600, height: 1.2, letterSpacing: -0.2, color: color);

  static TextStyle cardTitle(Color color) =>
      TextStyle(fontFamily: sans, fontSize: 16.5, fontWeight: FontWeight.w600, height: 1.25, color: color);

  static TextStyle body(Color color, {double size = 15, double height = 1.5, FontWeight weight = FontWeight.w400}) =>
      TextStyle(fontFamily: sans, fontSize: size, height: height, fontWeight: weight, color: color);

  static TextStyle label(Color color, {double size = 14.5, FontWeight weight = FontWeight.w500}) =>
      TextStyle(fontFamily: sans, fontSize: size, height: 1.25, fontWeight: weight, color: color);

  static TextStyle meta(Color color, {double size = 13}) =>
      TextStyle(fontFamily: sans, fontSize: size, height: 1.35, color: color, fontFeatures: _tabular);

  static TextStyle number(Color color, {double size = 13, FontWeight weight = FontWeight.w600}) =>
      TextStyle(fontFamily: sans, fontSize: size, fontWeight: weight, height: 1.2, color: color, fontFeatures: _tabular);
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
