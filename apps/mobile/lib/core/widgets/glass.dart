import 'dart:ui' as ui;

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../theme/tokens.dart';

/// System preferences Flutter does not report itself. iOS: Reduce Transparency, read through a small channel in
/// AppDelegate.swift. Other platforms have no equivalent and stay false.
class MaterialPreferences extends ValueNotifier<bool> {
  MaterialPreferences() : super(false);

  static const _channel = MethodChannel('cinematch/accessibility');

  bool get reduceTransparency => value;

  Future<void> start() async {
    if (defaultTargetPlatform != TargetPlatform.iOS) return;
    _channel.setMethodCallHandler((call) async {
      if (call.method == 'reduceTransparencyChanged') value = call.arguments == true;
    });
    try {
      value = await _channel.invokeMethod<bool>('reduceTransparency') ?? false;
    } on MissingPluginException {
      // Running without the native side (tests, other embedders): keep the default.
    } on PlatformException {
      // Same: the preference is optional.
    }
  }
}

class MaterialPreferencesScope extends InheritedNotifier<MaterialPreferences> {
  const MaterialPreferencesScope({super.key, required MaterialPreferences preferences, required super.child})
    : super(notifier: preferences);

  static bool reduceTransparencyOf(BuildContext context) =>
      context.dependOnInheritedWidgetOfExactType<MaterialPreferencesScope>()?.notifier?.reduceTransparency ?? false;
}

/// True when translucent materials should become opaque: Reduce Transparency or Increase Contrast.
bool solidMaterials(BuildContext context) => MediaQuery.highContrastOf(context) || MaterialPreferencesScope.reduceTransparencyOf(context);

/// Blur, then a gentle saturation lift so colour from the artwork behind still reads through the glass.
final ui.ImageFilter _glassFilter = ui.ImageFilter.compose(
  outer: const ui.ColorFilter.matrix(<double>[
    // Saturation 1.35 with Rec. 709 luminance weights.
    1.2756, -0.2503, -0.0253, 0, 0, //
    -0.0744, 1.0997, -0.0253, 0, 0, //
    -0.0744, -0.2503, 1.3247, 0, 0, //
    0, 0, 0, 1, 0, //
  ]),
  inner: ui.ImageFilter.blur(sigmaX: 22, sigmaY: 22, tileMode: TileMode.mirror),
);

/// Translucent control surface for the navigation/control layer (tab bar, floating buttons). Flutter-drawn: it blurs and
/// tints what is behind it and adds a thin light edge for depth. With [solidMaterials] it is an opaque surface instead.
/// [overArtwork] uses the darker, theme-independent tint so light text stays legible over bright posters (HIG: dim
/// clear glass over bright media).
class GlassSurface extends StatelessWidget {
  const GlassSurface({super.key, required this.child, required this.borderRadius, this.overArtwork = false, this.shadow = false});

  final Widget child;
  final BorderRadius borderRadius;
  final bool overArtwork;
  final bool shadow;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final solid = solidMaterials(context);
    final highContrast = MediaQuery.highContrastOf(context);
    final shadows = shadow
        ? [
            BoxShadow(
              color: Colors.black.withValues(alpha: c.isDark || overArtwork ? 0.32 : 0.12),
              blurRadius: 22,
              offset: const Offset(0, 8),
            ),
          ]
        : null;

    if (solid) {
      return DecoratedBox(
        decoration: BoxDecoration(
          color: overArtwork ? const Color(0xF2101114) : c.sidebar,
          borderRadius: borderRadius,
          border: Border.all(
            color: highContrast ? (overArtwork ? Cm.mediaFg : c.fg).withValues(alpha: 0.55) : (overArtwork ? Cm.mediaLine : c.lineStrong),
          ),
          boxShadow: shadows,
        ),
        child: child,
      );
    }

    final tint = overArtwork
        ? Cm.mediaScrim.withValues(alpha: 0.42)
        // Dense enough that labels stay legible over any poster (bright or dark), light enough for colour to show.
        : (c.isDark ? c.canvas.withValues(alpha: 0.62) : const Color(0xFFF7F4EE).withValues(alpha: 0.78));
    return DecoratedBox(
      decoration: BoxDecoration(borderRadius: borderRadius, boxShadow: shadows),
      child: ClipRRect(
        borderRadius: borderRadius,
        child: BackdropFilter(
          filter: _glassFilter,
          child: CustomPaint(
            foregroundPainter: _GlassEdgePainter(borderRadius: borderRadius, light: !c.isDark && !overArtwork),
            // Tint and sheen are separate layers: a BoxDecoration ignores its colour when it also has a gradient.
            child: ColoredBox(
              color: tint,
              child: DecoratedBox(
                decoration: BoxDecoration(
                  // A faint sheen at the top edge; nothing moves or glows.
                  gradient: LinearGradient(
                    begin: Alignment.topCenter,
                    end: Alignment.bottomCenter,
                    colors: [
                      Colors.white.withValues(alpha: c.isDark || overArtwork ? 0.07 : 0.22),
                      Colors.white.withValues(alpha: 0),
                    ],
                    stops: const [0, 0.55],
                  ),
                ),
                child: child,
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _GlassEdgePainter extends CustomPainter {
  _GlassEdgePainter({required this.borderRadius, required this.light});
  final BorderRadius borderRadius;
  final bool light;

  @override
  void paint(Canvas canvas, Size size) {
    final rect = Offset.zero & size;
    final paint = Paint()
      ..style = PaintingStyle.stroke
      ..strokeWidth = 1
      ..shader = LinearGradient(
        begin: Alignment.topCenter,
        end: Alignment.bottomCenter,
        colors: light
            ? [Colors.white.withValues(alpha: 0.95), const Color(0x1A1C1610), const Color(0x261C1610)]
            : [Colors.white.withValues(alpha: 0.26), Colors.white.withValues(alpha: 0.06), Colors.white.withValues(alpha: 0.12)],
        stops: const [0, 0.6, 1],
      ).createShader(rect);
    canvas.drawRRect(borderRadius.toRRect(rect.deflate(0.5)), paint);
  }

  @override
  bool shouldRepaint(_GlassEdgePainter old) => old.light != light || old.borderRadius != borderRadius;
}

/// Background blur for bars and chips that honours Reduce Transparency / Increase Contrast (no blur then; callers make
/// their tint opaque with [frostedAlpha]).
class Frosted extends StatelessWidget {
  const Frosted({super.key, required this.filter, required this.child});
  final ui.ImageFilter filter;
  final Widget child;

  @override
  Widget build(BuildContext context) => solidMaterials(context) ? child : BackdropFilter(filter: filter, child: child);
}

/// The tint opacity for a frosted bar: [translucent] normally, fully opaque when materials must be solid.
double frostedAlpha(BuildContext context, double translucent) => solidMaterials(context) ? 1 : translucent;
