import 'package:flutter/cupertino.dart' show CupertinoPageTransitionsBuilder, CupertinoThemeData;
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import 'tokens.dart';
import 'typography.dart';

/// Material is only the plumbing (text selection, scrolling, sheets); the look comes from the tokens.
ThemeData buildTheme(CmColors c) {
  final brightness = c.isDark ? Brightness.dark : Brightness.light;
  final scheme = ColorScheme(
    brightness: brightness,
    primary: Cm.cream,
    onPrimary: Cm.creamFg,
    secondary: c.emphasis,
    onSecondary: c.canvas,
    error: Cm.alert,
    onError: Colors.white,
    surface: c.canvas,
    onSurface: c.fg,
    surfaceContainerHighest: c.surfaceRaised,
    outline: c.lineStrong,
    outlineVariant: c.line,
  );
  final base = ThemeData(useMaterial3: true, brightness: brightness, colorScheme: scheme, fontFamily: CmType.sans, extensions: [c]);
  return base.copyWith(
    cupertinoOverrideTheme: CupertinoThemeData(
      brightness: brightness,
      primaryColor: c.isDark ? Cm.cream : c.emphasis,
      scaffoldBackgroundColor: c.canvas,
      barBackgroundColor: c.canvas,
    ),
    scaffoldBackgroundColor: c.canvas,
    canvasColor: c.canvas,
    splashFactory: NoSplash.splashFactory,
    highlightColor: c.overlayActive,
    hoverColor: c.overlayHover,
    focusColor: c.overlayActive,
    dividerColor: c.line,
    textTheme: base.textTheme.apply(bodyColor: c.fg, displayColor: c.fg, fontFamily: CmType.sans),
    iconTheme: IconThemeData(color: c.fg, size: 20),
    textSelectionTheme: TextSelectionThemeData(
      cursorColor: c.fg,
      selectionColor: c.emphasis.withValues(alpha: 0.35),
      selectionHandleColor: c.emphasis,
    ),
    appBarTheme: AppBarTheme(
      backgroundColor: Colors.transparent,
      surfaceTintColor: Colors.transparent,
      elevation: 0,
      foregroundColor: c.fg,
      systemOverlayStyle: c.isDark ? SystemUiOverlayStyle.light : SystemUiOverlayStyle.dark,
    ),
    bottomSheetTheme: BottomSheetThemeData(
      backgroundColor: c.sidebar,
      surfaceTintColor: Colors.transparent,
      modalBarrierColor: Colors.black.withValues(alpha: 0.6),
      showDragHandle: true,
      dragHandleColor: c.lineStrong,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(Radii.sheet))),
    ),
    dialogTheme: DialogThemeData(
      backgroundColor: c.sidebar,
      surfaceTintColor: Colors.transparent,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: BorderSide(color: c.line),
      ),
    ),
    snackBarTheme: SnackBarThemeData(
      backgroundColor: c.surfaceRaised,
      contentTextStyle: CmType.body(c.fg, size: 14),
      actionTextColor: Cm.cream,
      behavior: SnackBarBehavior.floating,
      elevation: 0,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(Radii.control),
        side: BorderSide(color: c.lineStrong),
      ),
    ),
    progressIndicatorTheme: ProgressIndicatorThemeData(color: c.fg, linearTrackColor: c.line),
    pageTransitionsTheme: const PageTransitionsTheme(
      builders: {TargetPlatform.android: PredictiveBackPageTransitionsBuilder(), TargetPlatform.iOS: CupertinoPageTransitionsBuilder()},
    ),
  );
}
