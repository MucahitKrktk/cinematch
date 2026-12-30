import 'dart:ui' as ui;

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter/rendering.dart';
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

/// The lens behind [GlassSurface.refract]; null until loaded, or where the renderer cannot run shaders on a backdrop.
abstract final class GlassLens {
  static ui.FragmentProgram? _program;

  static Future<void> load() async {
    if (!ui.ImageFilter.isShaderFilterSupported) return;
    try {
      _program = await ui.FragmentProgram.fromAsset('shaders/glass.frag');
    } catch (_) {
      // Without the lens the glass falls back to a plain blur.
    }
  }
}

/// Slight blur, then a gentle saturation lift so colour from the artwork behind still reads through the glass.
final ui.ImageFilter _glassFilter = ui.ImageFilter.compose(
  outer: const ui.ColorFilter.matrix(<double>[
    // Saturation 1.35 with Rec. 709 luminance weights.
    1.2756, -0.2503, -0.0253, 0, 0, //
    -0.0744, 1.0997, -0.0253, 0, 0, //
    -0.0744, -0.2503, 1.3247, 0, 0, //
    0, 0, 0, 1, 0, //
  ]),
  inner: ui.ImageFilter.blur(sigmaX: 9, sigmaY: 9, tileMode: TileMode.mirror),
);

/// Clear glass for the control layer (tab bar, floating buttons), after Apple's Liquid Glass but drawn by Flutter so it
/// looks the same on every system version. What is behind it stays recognisable; a light rim gives it an edge.
///
/// With [refract] the rim also bends the picture like a lens. That needs the capsule's place on the screen while
/// painting, so it is only for surfaces that do not move with a scroll view or a page transition; the rest blur.
/// [overArtwork] is the look over pictures (dimmed slightly, white content); otherwise it follows the theme.
/// With [solidMaterials] it is an opaque surface instead.
class GlassSurface extends StatelessWidget {
  const GlassSurface({
    super.key,
    required this.child,
    required this.borderRadius,
    this.overArtwork = false,
    this.shadow = false,
    this.refract = false,
    this.bend = 18,
    this.bezel = 18,
  });

  final Widget child;
  final BorderRadius borderRadius;
  final bool overArtwork;
  final bool shadow;
  final bool refract;

  /// How far the rim reaches inwards for its picture, and how wide the rim is (logical pixels).
  final double bend;
  final double bezel;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final dark = c.isDark || overArtwork;
    final highContrast = MediaQuery.highContrastOf(context);
    final shadows = shadow
        ? [
            BoxShadow(
              color: Colors.black.withValues(alpha: dark ? 0.25 : 0.12),
              blurRadius: 30,
              offset: const Offset(0, 10),
            ),
          ]
        : null;

    if (solidMaterials(context)) {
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

    final program = refract ? GlassLens._program : null;
    final surface = CustomPaint(
      foregroundPainter: _GlassRimPainter(borderRadius: borderRadius, dark: dark),
      child: ColoredBox(
        // The lens dims by itself; the light theme needs a wash for dark ink.
        color: dark ? Cm.mediaScrim.withValues(alpha: program != null ? 0 : 0.34) : Colors.white.withValues(alpha: 0.58),
        child: child,
      ),
    );
    return DecoratedBox(
      decoration: BoxDecoration(borderRadius: borderRadius, boxShadow: shadows),
      child: ClipRRect(
        borderRadius: borderRadius,
        child: program != null
            ? _Lens(
                program: program,
                pixelRatio: MediaQuery.devicePixelRatioOf(context),
                bend: bend,
                bezel: bezel,
                dim: dark ? 0.26 : 0,
                child: surface,
              )
            : BackdropFilter(filter: _glassFilter, child: surface),
      ),
    );
  }
}

/// Backdrop filter whose shader knows where on the screen the capsule is.
class _Lens extends SingleChildRenderObjectWidget {
  const _Lens({required this.program, required this.pixelRatio, required this.bend, required this.bezel, required this.dim, super.child});
  final ui.FragmentProgram program;
  final double pixelRatio;
  final double bend;
  final double bezel;
  final double dim;

  @override
  RenderObject createRenderObject(BuildContext context) => _RenderLens(program.fragmentShader())
    ..pixelRatio = pixelRatio
    ..bend = bend
    ..bezel = bezel
    ..dim = dim;

  @override
  void updateRenderObject(BuildContext context, covariant _RenderLens object) {
    object
      ..pixelRatio = pixelRatio
      ..bend = bend
      ..bezel = bezel
      ..dim = dim
      ..markNeedsPaint();
  }
}

class _RenderLens extends RenderProxyBox {
  _RenderLens(this._shader);
  final ui.FragmentShader _shader;
  double pixelRatio = 1;
  double bend = 0;
  double bezel = 1;
  double dim = 0;

  @override
  bool get alwaysNeedsCompositing => child != null;

  @override
  void paint(PaintingContext context, Offset offset) {
    if (child == null) return;
    final rect = MatrixUtils.transformRect(getTransformTo(null), Offset.zero & size);
    // The shader works in the backdrop's own (physical) pixels.
    _shader
      ..setFloat(2, rect.left * pixelRatio)
      ..setFloat(3, rect.top * pixelRatio)
      ..setFloat(4, rect.width * pixelRatio)
      ..setFloat(5, rect.height * pixelRatio)
      ..setFloat(6, bezel * pixelRatio)
      ..setFloat(7, bend * pixelRatio)
      ..setFloat(8, 4 * pixelRatio)
      ..setFloat(9, dim);
    final layer = (this.layer as BackdropFilterLayer?) ?? BackdropFilterLayer();
    layer.filter = ui.ImageFilter.shader(_shader);
    context.pushLayer(layer, super.paint, offset);
    this.layer = layer;
  }

  @override
  void dispose() {
    _shader.dispose();
    super.dispose();
  }
}

/// The light on the glass: bright on the top-left and bottom-right edges, faint between, with a soft sheen inside.
class _GlassRimPainter extends CustomPainter {
  _GlassRimPainter({required this.borderRadius, required this.dark});
  final BorderRadius borderRadius;
  final bool dark;

  @override
  void paint(Canvas canvas, Size size) {
    final rect = Offset.zero & size;
    LinearGradient light(List<double> alphas) => LinearGradient(
      begin: Alignment.topLeft,
      end: Alignment.bottomRight,
      colors: [for (final a in alphas) Colors.white.withValues(alpha: a)],
      stops: const [0, 0.32, 0.72, 1],
    );
    canvas
      ..drawRRect(borderRadius.toRRect(rect), Paint()..shader = light(const [0.13, 0.02, 0, 0.07]).createShader(rect))
      ..drawRRect(
        borderRadius.toRRect(rect.deflate(0.5)),
        Paint()
          ..style = PaintingStyle.stroke
          ..strokeWidth = 1
          ..shader =
              (dark
                      ? light(const [0.72, 0.24, 0.2, 0.5])
                      : const LinearGradient(
                          begin: Alignment.topLeft,
                          end: Alignment.bottomRight,
                          colors: [Colors.white, Color(0x1F111113), Color(0x29111113)],
                        ))
                  .createShader(rect),
      );
  }

  @override
  bool shouldRepaint(_GlassRimPainter old) => old.dark != dark || old.borderRadius != borderRadius;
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
