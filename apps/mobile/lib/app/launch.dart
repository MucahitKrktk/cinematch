import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../core/theme/tokens.dart';
import '../core/theme/typography.dart';
import 'launch_scene.dart';

/// Continues the native launch screen (same canvas, same mark, same place): the mark lights up like a projector, its
/// beam sweeps a wall of posters once, then the lens opens onto the app ([brief] launches skip the sweep). The stored session is restored and the app's
/// first frames are built meanwhile; when that takes longer, the projector simply keeps turning, so a slow or
/// unreachable server never leaves a blank window. A tap skips it; a deep link or reduced motion gets a short fade.
class LaunchGate<T> extends StatefulWidget {
  const LaunchGate({super.key, required this.prepare, required this.builder, this.brief});

  /// Runs once, after the first frame is scheduled.
  final Future<T> Function() prepare;

  /// Whether to leave out the turn: the lamp catches and the lens opens at once. The whole scene is a welcome, not a
  /// toll for every launch.
  final Future<bool> Function()? brief;

  /// [link] is the location of a deep link that arrived while preparing: no router was listening yet, so it becomes
  /// the app's start location.
  final Widget Function(T value, String? link) builder;

  @override
  State<LaunchGate<T>> createState() => _LaunchGateState<T>();
}

class _LaunchGateState<T> extends State<LaunchGate<T>> with WidgetsBindingObserver, TickerProviderStateMixin {
  late final _lamp = AnimationController(vsync: this, duration: const Duration(milliseconds: 320));
  late final _turn = AnimationController.unbounded(vsync: this);
  late final _open = AnimationController(vsync: this, duration: const Duration(milliseconds: 680));

  /// The app's first frames are its slowest, so the turn waits this long for them; after that it covers them.
  static const _patience = Duration(milliseconds: 650);
  Timer? _patienceTimer;

  final _built = Completer<void>();
  final _skipped = Completer<void>();
  Widget? _app;
  String? _link;
  bool _fade = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    unawaited(_prepare());
    unawaited(_play());
  }

  Future<void> _prepare() async {
    final value = await widget.prepare();
    if (!mounted) return;
    setState(() => _app = widget.builder(value, _link));
    // The router's first frame is empty; the app is shown once there is something to see.
    for (var i = 0; i < 2; i++) {
      await WidgetsBinding.instance.endOfFrame;
    }
    _built.complete();
  }

  Future<void> _play() async {
    final features = WidgetsBinding.instance.platformDispatcher.accessibilityFeatures;
    _fade = features.disableAnimations || features.reduceMotion;
    if (!_fade) {
      final brief = await widget.brief?.call() ?? false;
      if (!mounted) return;
      if (brief) {
        _lamp.duration = const Duration(milliseconds: 200);
        _open.duration = const Duration(milliseconds: 460);
      }
      final patience = Completer<void>();
      _patienceTimer = Timer(_patience, patience.complete);
      await _until(
        Future.wait([
          _lamp.forward().orCancel,
          Future.any([_built.future, patience.future]),
        ]),
      );
      if (!mounted) return;
      if (_link == null) {
        if (!brief) await _until(_turn.animateTo(1, duration: const Duration(milliseconds: 1350), curve: Curves.easeInOutSine).orCancel);
        while (mounted && !_built.isCompleted) {
          final next = _turn.value.floorToDouble() + 1;
          await _until(_turn.animateTo(next, duration: const Duration(milliseconds: 1600)).orCancel);
        }
      }
    }
    await _built.future;
    if (!mounted) return;
    if (_link != null) setState(() => _fade = true);
    if (_fade) _open.duration = const Duration(milliseconds: 320);
    if (!_fade) unawaited(HapticFeedback.lightImpact());
    await _until(_open.forward().orCancel, skippable: false);
    if (mounted) setState(() {}); // the scene is no longer needed
  }

  /// Ends early when the member taps; a controller stopped by [dispose] is no error.
  Future<void> _until(Future<Object?> step, {bool skippable = true}) =>
      Future.any([step, if (skippable && !_skipped.isCompleted) _skipped.future]).catchError((_) => null, test: (e) => e is TickerCanceled);

  void _skip() {
    if (!_skipped.isCompleted) _skipped.complete();
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _patienceTimer?.cancel();
    _lamp.dispose();
    _turn.dispose();
    _open.dispose();
    super.dispose();
  }

  @override
  Future<bool> didPushRouteInformation(RouteInformation routeInformation) async {
    if (_app != null) return false; // the router's from here on
    final uri = routeInformation.uri;
    _link = Uri(
      path: uri.path.isEmpty ? '/' : uri.path,
      query: uri.hasQuery ? uri.query : null,
      fragment: uri.hasFragment ? uri.fragment : null,
    ).toString();
    return true;
  }

  @override
  Widget build(BuildContext context) => Stack(
    textDirection: TextDirection.ltr,
    fit: StackFit.expand,
    children: [
      if (!_open.isCompleted)
        GestureDetector(
          key: const ValueKey('launch'),
          excludeFromSemantics: true,
          onTap: _skip,
          child: LaunchView(lamp: _lamp, turn: _turn, open: _open),
        ),
      if (_app case final app?)
        // The same widgets before, during and after, so the app keeps its state.
        ExcludeSemantics(
          key: const ValueKey('app'),
          excluding: _open.isDismissed && !_built.isCompleted,
          child: FadeTransition(
            opacity: _fade ? _open : kAlwaysCompleteAnimation,
            child: ClipPath(
              clipper: _fade ? null : LensClipper(_open),
              clipBehavior: _open.isCompleted || _fade ? Clip.none : Clip.antiAlias,
              child: ScaleTransition(
                scale: _fade
                    ? kAlwaysCompleteAnimation
                    : _open.drive(Tween(begin: 1.1, end: 1.0).chain(CurveTween(curve: Curves.easeOutCubic))),
                child: app,
              ),
            ),
          ),
        ),
    ],
  );
}

class LaunchView extends StatelessWidget {
  const LaunchView({super.key, required this.lamp, required this.turn, required this.open});
  final Animation<double> lamp;
  final Animation<double> turn;
  final Animation<double> open;

  @override
  Widget build(BuildContext context) => AnnotatedRegion<SystemUiOverlayStyle>(
    value: SystemUiOverlayStyle.light,
    child: Semantics(
      label: 'CineMatch açılıyor',
      textDirection: TextDirection.ltr,
      child: Directionality(
        textDirection: TextDirection.ltr,
        child: Stack(
          fit: StackFit.expand,
          children: [
            CustomPaint(
              painter: LaunchScenePainter(lamp: lamp, turn: turn, open: open),
            ),
            // The name lights up when the beam comes past it, and stays.
            Center(
              child: Transform.translate(
                offset: const Offset(0, 122),
                child: AnimatedBuilder(
                  animation: Listenable.merge([turn, open]),
                  builder: (context, child) =>
                      Opacity(opacity: ((turn.value - 0.14) / 0.12).clamp(0.0, 1.0) * (1 - open.value * 4).clamp(0.0, 1.0), child: child),
                  child: ExcludeSemantics(
                    child: MediaQuery.withNoTextScaling(
                      child: Text('CineMatch', style: CmType.display(30, color: Cm.brand)),
                    ),
                  ),
                ),
              ),
            ),
          ],
        ),
      ),
    ),
  );
}
