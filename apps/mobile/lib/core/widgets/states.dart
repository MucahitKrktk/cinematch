import 'package:flutter/material.dart';

import '../../app/app_state.dart';
import '../../data/api.dart';
import '../theme/tokens.dart';
import '../theme/typography.dart';
import 'buttons.dart';
import '../theme/app_icons.dart';

/// Loads data for a screen and renders loading / error / offline states consistently.
/// Reloads when [reloadKey] changes (e.g. the app revision after a mutation) while keeping the previous data on screen.
/// Inside a [Loader]'s builder: true while it fetches again and still shows the previous answer.
class LoaderRefreshing extends InheritedWidget {
  const LoaderRefreshing({super.key, required this.refreshing, required super.child});
  final bool refreshing;

  static bool of(BuildContext context) => context.dependOnInheritedWidgetOfExactType<LoaderRefreshing>()?.refreshing ?? false;

  @override
  bool updateShouldNotify(LoaderRefreshing old) => old.refreshing != refreshing;
}

class Loader<T> extends StatefulWidget {
  const Loader({super.key, required this.load, required this.builder, this.reloadKey, this.loading, this.errorTitle});

  final Future<T> Function() load;
  final Widget Function(BuildContext context, T data, Future<void> Function() reload) builder;
  final Object? reloadKey;
  final Widget? loading;
  final String? errorTitle;

  @override
  State<Loader<T>> createState() => _LoaderState<T>();
}

class _LoaderState<T> extends State<Loader<T>> {
  T? _data;
  Object? _error;
  bool _busy = false;
  int _ticket = 0;

  @override
  void initState() {
    super.initState();
    _run();
  }

  @override
  void didUpdateWidget(covariant Loader<T> old) {
    super.didUpdateWidget(old);
    if (old.reloadKey != widget.reloadKey) _run();
  }

  Future<void> _run() async {
    final ticket = ++_ticket;
    setState(() => _busy = true);
    try {
      final data = await widget.load();
      if (!mounted || ticket != _ticket) return;
      setState(() {
        _data = data;
        _error = null;
        _busy = false;
      });
    } catch (e) {
      if (!mounted || ticket != _ticket) return;
      setState(() {
        _error = e;
        _busy = false;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final data = _data;
    if (data != null && (_error == null || _busy)) {
      return LoaderRefreshing(
        refreshing: _busy,
        child: Builder(builder: (context) => widget.builder(context, data, _run)),
      );
    }
    if (_error != null) return ErrorState(error: _error!, title: widget.errorTitle, onRetry: _run, busy: _busy);
    return widget.loading ??
        const Center(
          child: Padding(
            padding: EdgeInsets.all(40),
            child: SizedBox.square(dimension: 22, child: CircularProgressIndicator.adaptive(strokeWidth: 2)),
          ),
        );
  }
}

bool isOffline(Object error) => error is ApiException && error.kind == ApiErrorKind.offline;

String errorMessage(Object error, {String fallback = 'Bir şeyler ters gitti. Tekrar dener misin?'}) {
  if (error is ApiException) {
    return switch (error.kind) {
      ApiErrorKind.offline => 'Bağlantı yok. İnternetin geri geldiğinde tekrar dene.',
      ApiErrorKind.invalidCredentials => 'E-posta ya da şifre hatalı.',
      ApiErrorKind.notFound => 'Aradığın içerik bulunamadı.',
      ApiErrorKind.signInRequired => 'Bunun için bir hesap gerekli.',
      _ => error.message ?? fallback,
    };
  }
  return fallback;
}

class ErrorState extends StatelessWidget {
  const ErrorState({super.key, required this.error, required this.onRetry, this.title, this.busy = false, this.compact = false});
  final Object error;
  final VoidCallback onRetry;
  final String? title;
  final bool busy;
  final bool compact;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final offline = isOffline(error);
    return Center(
      child: Padding(
        padding: EdgeInsets.all(compact ? 16 : 32),
        child: Semantics(
          liveRegion: true,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Icon(offline ? AppIcons.offline : AppIcons.alert, size: 28, color: c.fgMuted),
              const SizedBox(height: 14),
              Text(
                offline ? 'Çevrimdışısın' : (title ?? 'Yüklenemedi'),
                style: CmType.display(22, color: c.fg),
                textAlign: TextAlign.center,
              ),
              const SizedBox(height: 8),
              Text(errorMessage(error), style: CmType.body(c.fgMuted, size: 14.5), textAlign: TextAlign.center),
              if (offline && AppScope.read(context).offlineSimulated) ...[
                const SizedBox(height: 6),
                Text(
                  'Prototip: Ayarlar › Prototip bölümünden kapatabilirsin.',
                  style: CmType.meta(c.fgSubtle),
                  textAlign: TextAlign.center,
                ),
              ],
              const SizedBox(height: 18),
              CmButton(label: 'Tekrar dene', icon: AppIcons.refresh, variant: ButtonVariant.outline, busy: busy, onPressed: onRetry),
            ],
          ),
        ),
      ),
    );
  }
}

/// Dashed panel with a serif line, one sentence and an optional action (web empty states).
class EmptyState extends StatelessWidget {
  const EmptyState({
    super.key,
    required this.title,
    this.body,
    this.icon,
    this.action,
    this.margin = const EdgeInsets.symmetric(horizontal: Space.gutter),
  });
  final String title;
  final String? body;
  final IconData? icon;
  final Widget? action;
  final EdgeInsets margin;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Padding(
      padding: margin,
      child: CustomPaint(
        painter: DashedBorderPainter(color: c.lineStrong, radius: Radii.card),
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 22, vertical: 28),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              if (icon != null) ...[Icon(icon, size: 24, color: c.fgMuted), const SizedBox(height: 12)],
              Text(
                title,
                style: CmType.display(18, color: c.fg),
                textAlign: TextAlign.center,
              ),
              if (body != null) ...[
                const SizedBox(height: 8),
                Text(body!, style: CmType.body(c.fgMuted, size: 14.5), textAlign: TextAlign.center),
              ],
              if (action != null) ...[const SizedBox(height: 18), action!],
            ],
          ),
        ),
      ),
    );
  }
}

class DashedBorderPainter extends CustomPainter {
  DashedBorderPainter({required this.color, this.radius = 10, this.dash = 5, this.gap = 4});
  final Color color;
  final double radius;
  final double dash;
  final double gap;

  @override
  void paint(Canvas canvas, Size size) {
    final paint = Paint()
      ..color = color
      ..style = PaintingStyle.stroke
      ..strokeWidth = 1;
    final path = Path()..addRRect(RRect.fromRectAndRadius(Offset.zero & size, Radius.circular(radius)));
    for (final metric in path.computeMetrics()) {
      var d = 0.0;
      while (d < metric.length) {
        canvas.drawPath(metric.extractPath(d, d + dash), paint);
        d += dash + gap;
      }
    }
  }

  @override
  bool shouldRepaint(DashedBorderPainter old) => old.color != color;
}

/// Same-geometry placeholder with a soft shimmer (stops under reduced motion).
class Skeleton extends StatefulWidget {
  const Skeleton({super.key, this.width, this.height, this.radius = Radii.card, this.aspectRatio});
  final double? width;
  final double? height;
  final double radius;
  final double? aspectRatio;

  @override
  State<Skeleton> createState() => _SkeletonState();
}

class _SkeletonState extends State<Skeleton> with SingleTickerProviderStateMixin {
  late final AnimationController _c = AnimationController(vsync: this, duration: const Duration(milliseconds: 1600));

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (Motion.reduced(context)) {
      _c.stop();
    } else if (!_c.isAnimating) {
      _c.repeat();
    }
  }

  @override
  void dispose() {
    _c.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    Widget box = AnimatedBuilder(
      animation: _c,
      builder: (context, _) => Container(
        width: widget.width,
        height: widget.height,
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(widget.radius),
          gradient: LinearGradient(
            begin: Alignment(-1.6 + _c.value * 3.2, 0),
            end: Alignment(-0.6 + _c.value * 3.2, 0),
            colors: [c.surface, c.surfaceRaised, c.surface],
          ),
        ),
      ),
    );
    if (widget.aspectRatio != null) box = AspectRatio(aspectRatio: widget.aspectRatio!, child: box);
    return ExcludeSemantics(child: box);
  }
}

void showMessage(BuildContext context, String message, {String? actionLabel, VoidCallback? onAction}) =>
    showMessageOn(ScaffoldMessenger.of(context), message, actionLabel: actionLabel, onAction: onAction);

/// For a widget that may be gone by the time there is something to say (a card that leaves its list): take the
/// messenger first, then act.
void showMessageOn(ScaffoldMessengerState messenger, String message, {String? actionLabel, VoidCallback? onAction}) {
  messenger.hideCurrentSnackBar();
  messenger.showSnackBar(
    SnackBar(
      content: Text(message),
      duration: Duration(seconds: onAction != null ? 5 : 3),
      action: onAction == null ? null : SnackBarAction(label: actionLabel ?? 'Geri al', onPressed: onAction),
    ),
  );
}

/// Set by the app: how a guest is asked to sign in when a members-only action was tried (kept out of this file so
/// the core widgets do not depend on the auth feature).
void Function(BuildContext context)? onSignInRequired;

void showError(BuildContext context, Object error) {
  if (error is ApiException && error.kind == ApiErrorKind.signInRequired && onSignInRequired != null) {
    onSignInRequired!(context);
    return;
  }
  showMessage(context, errorMessage(error));
}
