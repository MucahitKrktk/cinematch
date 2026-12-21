import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../core/theme/tokens.dart';

/// Continues the native launch screen (same canvas, same mark, same place) while the stored session is restored, then
/// fades into the app. A slow or unreachable server therefore never leaves a blank window.
class LaunchGate<T> extends StatefulWidget {
  const LaunchGate({super.key, required this.prepare, required this.builder});

  /// Runs once, after the first frame is scheduled.
  final Future<T> Function() prepare;

  /// [link] is the location of a deep link that arrived while preparing: no router was listening yet, so it becomes
  /// the app's start location.
  final Widget Function(T value, String? link) builder;

  @override
  State<LaunchGate<T>> createState() => _LaunchGateState<T>();
}

class _LaunchGateState<T> extends State<LaunchGate<T>> with WidgetsBindingObserver, SingleTickerProviderStateMixin {
  late final AnimationController _fade = AnimationController(vsync: this, duration: const Duration(milliseconds: 320));
  Widget? _app;
  String? _link;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    unawaited(_prepare());
  }

  Future<void> _prepare() async {
    final value = await widget.prepare();
    if (!mounted) return;
    setState(() => _app = widget.builder(value, _link));
    // The app's first frames are its slowest and the router's first one is empty. They are built behind the mark; the
    // fade starts once they are done, so it neither skips nor shows an empty window.
    for (var i = 0; i < 2; i++) {
      await WidgetsBinding.instance.endOfFrame;
    }
    if (!mounted) return;
    await _fade.forward().orCancel.catchError((_) {});
    if (mounted) setState(() {}); // the launch view is no longer needed
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _fade.dispose();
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
      if (!_fade.isCompleted) const LaunchView(key: ValueKey('launch')),
      if (_app case final app?) FadeTransition(key: const ValueKey('app'), opacity: _fade, child: app),
    ],
  );
}

class LaunchView extends StatefulWidget {
  const LaunchView({super.key});

  @override
  State<LaunchView> createState() => _LaunchViewState();
}

class _LaunchViewState extends State<LaunchView> {
  /// Only a start that takes noticeably long shows progress; a normal one goes from the mark straight to the app.
  static const _patience = Duration(milliseconds: 1500);
  bool _slow = false;
  late final Timer _timer = Timer(_patience, () => setState(() => _slow = true));

  @override
  void initState() {
    super.initState();
    _timer;
  }

  @override
  void dispose() {
    _timer.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AnnotatedRegion<SystemUiOverlayStyle>(
    value: SystemUiOverlayStyle.light,
    child: Directionality(
      textDirection: TextDirection.ltr,
      child: ColoredBox(
        color: CmColors.dark.canvas,
        child: Stack(
          alignment: Alignment.center,
          fit: StackFit.expand,
          children: [
            const Center(
              child: CustomPaint(size: Size.square(150), painter: _MarkPainter()),
            ),
            Align(
              alignment: const Alignment(0, 0.45),
              child: AnimatedOpacity(
                opacity: _slow ? 1 : 0,
                duration: const Duration(milliseconds: 300),
                child: _slow
                    ? const SizedBox.square(
                        dimension: 22,
                        child: CircularProgressIndicator(strokeWidth: 1.6, color: Cm.cream, semanticsLabel: 'CineMatch açılıyor'),
                      )
                    : null,
              ),
            ),
          ],
        ),
      ),
    ),
  );
}

/// The CineMatch mark, from the 32-unit drawing the web logo, the launcher icon and the native launch screens share.
class _MarkPainter extends CustomPainter {
  const _MarkPainter();

  @override
  void paint(Canvas canvas, Size size) {
    canvas.scale(size.width / 32);
    final ring = Path()
      ..moveTo(26.4, 10.2)
      ..arcToPoint(const Offset(26.4, 21.8), radius: const Radius.circular(12), largeArc: true, clockwise: false);
    canvas
      ..drawPath(
        ring,
        Paint()
          ..color = Cm.cream
          ..style = PaintingStyle.stroke
          ..strokeWidth = 3
          ..strokeCap = StrokeCap.round,
      )
      ..drawCircle(const Offset(16, 16), 5.2, Paint()..color = Cm.cream);
  }

  @override
  bool shouldRepaint(covariant _MarkPainter oldDelegate) => false;
}
