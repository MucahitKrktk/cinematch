import 'dart:math' as math;

import 'package:flutter/material.dart';

import '../../core/theme/app_icons.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/text_blocks.dart';

/// One step of the gesture guide; [direction] is where the demo card travels (zero: the last step, card comes back).
typedef _Step = ({String title, String body, IconData icon, Color? color, Offset direction});

List<_Step> _guideSteps() => [
  (
    title: 'Sağa kaydır: bana göre',
    body: 'Bu tarz yapımları sevdiğini öğreniriz ve benzerleri öne çıkar. İzlemiş olman gerekmez.',
    icon: AppIcons.forMe,
    color: Cm.yes,
    direction: const Offset(1, 0),
  ),
  (
    title: 'Sola kaydır: bana göre değil',
    body: 'Bu yapım sana bir daha önerilmez. Aynı türdeki diğer yapımlar önerilmeye devam eder.',
    icon: AppIcons.notForMe,
    color: Cm.no,
    direction: const Offset(-1, 0),
  ),
  (
    title: 'Yukarı kaydır: sonra izle',
    body: 'Listene eklenir; bir akşam ne izleyeceğini sorduğunda önce oradan seçeriz.',
    icon: AppIcons.watchlistOn,
    color: Cm.later,
    direction: const Offset(0, -1),
  ),
  (
    title: 'Daha önce izlediysen',
    body: 'Sağ üstteki “Zaten izledim” onu kütüphanene ekler ve sevip sevmediğini sorar. Yanlış kaydırırsan sol üstten geri alabilirsin.',
    icon: AppIcons.watched,
    color: null,
    direction: Offset.zero,
  ),
];

/// Shows the four-step swipe guide over everything (tab bar included); it can always be skipped.
Future<void> showSwipeTutorial(BuildContext context) => showGeneralDialog<void>(
  context: context,
  barrierLabel: 'Nasıl kullanılır',
  barrierColor: Colors.black.withValues(alpha: 0.6),
  transitionDuration: Motion.of(context, Motion.base),
  transitionBuilder: (context, animation, _, child) => FadeTransition(opacity: animation, child: child),
  pageBuilder: (context, _, _) => const SwipeTutorial(),
);

class SwipeTutorial extends StatefulWidget {
  const SwipeTutorial({super.key});

  @override
  State<SwipeTutorial> createState() => _SwipeTutorialState();
}

class _SwipeTutorialState extends State<SwipeTutorial> {
  final List<_Step> _steps = _guideSteps();
  int _index = 0;

  void _next() {
    if (_index == _steps.length - 1) {
      Navigator.of(context).pop();
    } else {
      setState(() => _index++);
    }
  }

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final step = _steps[_index];
    final last = _index == _steps.length - 1;
    final skip = CmButton(
      label: 'Atla',
      variant: ButtonVariant.ghost,
      expand: true,
      semanticLabel: 'Anlatımı atla',
      onPressed: () => Navigator.of(context).pop(),
    );
    final next = CmButton(label: last ? 'Başla' : 'İleri', icon: last ? null : AppIcons.forward, expand: true, onPressed: _next);
    return SafeArea(
      child: Center(
        child: Padding(
          padding: const EdgeInsets.all(Space.gutter),
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 420),
            child: Material(
              color: c.surface,
              borderRadius: BorderRadius.circular(Radii.poster),
              clipBehavior: Clip.antiAlias,
              child: SingleChildScrollView(
                padding: const EdgeInsets.all(22),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    Eyebrow('Nasıl kullanılır · ${_index + 1}/${_steps.length}'),
                    const SizedBox(height: 16),
                    ExcludeSemantics(
                      child: _Demo(key: ValueKey(_index), step: step),
                    ),
                    const SizedBox(height: 18),
                    Semantics(
                      header: true,
                      liveRegion: true,
                      child: Text(step.title, style: CmType.display(22, color: c.fg)),
                    ),
                    const SizedBox(height: 8),
                    Text(step.body, style: CmType.body(c.fgMuted, size: 15)),
                    const SizedBox(height: 22),
                    // Primary action full width, "Atla" right under it (one column at every text size).
                    next,
                    const SizedBox(height: 8),
                    skip,
                  ],
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// A small card that repeats the gesture of the step; still (in its end pose) under Reduce Motion.
class _Demo extends StatefulWidget {
  const _Demo({super.key, required this.step});
  final _Step step;

  @override
  State<_Demo> createState() => _DemoState();
}

class _DemoState extends State<_Demo> with SingleTickerProviderStateMixin {
  late final AnimationController _loop = AnimationController(vsync: this, duration: const Duration(milliseconds: 1800));

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (Motion.reduced(context)) {
      _loop
        ..stop()
        ..value = 0.6;
    } else if (!_loop.isAnimating) {
      _loop.repeat();
    }
  }

  @override
  void dispose() {
    _loop.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final step = widget.step;
    final undo = step.direction == Offset.zero;
    return ClipRect(
      child: SizedBox(
        height: 176,
        child: AnimatedBuilder(
          animation: _loop,
          builder: (context, _) {
            // 0–0.6: the card travels (undo: comes back); 0.6–0.85: hold; then it resets.
            final t = Curves.easeInOut.transform((_loop.value / 0.6).clamp(0.0, 1.0));
            final travel = undo ? 1 - t : t;
            final along = undo ? const Offset(1, 0) : step.direction;
            // Upward the card has less room above it; the frame clips it as it leaves.
            final offset = along * (along.dy != 0 ? 40 : 58) * travel;
            final fade = _loop.value > 0.85 ? 1 - (_loop.value - 0.85) / 0.15 : 1.0;
            final badge = undo ? t : travel;
            return Stack(
              alignment: Alignment.center,
              clipBehavior: Clip.none,
              children: [
                // The next card waiting behind.
                Container(
                  width: 92,
                  height: 132,
                  decoration: BoxDecoration(color: c.surfaceRaised, borderRadius: BorderRadius.circular(14)),
                ),
                Opacity(
                  opacity: fade,
                  child: Transform.translate(
                    offset: offset,
                    child: Transform.rotate(
                      angle: offset.dx / 58 * 10 * math.pi / 180,
                      child: Container(
                        width: 100,
                        height: 144,
                        decoration: BoxDecoration(
                          borderRadius: BorderRadius.circular(14),
                          border: Border.all(color: c.lineStrong),
                          gradient: LinearGradient(
                            begin: Alignment.topLeft,
                            end: Alignment.bottomRight,
                            colors: [
                              Color.lerp(c.surfaceRaised, step.color ?? c.fg, (step.color == null ? 0.16 : 0.85) * badge)!,
                              c.surfaceRaised,
                            ],
                          ),
                        ),
                        alignment: Alignment.center,
                        child: Opacity(
                          opacity: badge.clamp(0.0, 1.0),
                          child: Container(
                            width: 44,
                            height: 44,
                            decoration: BoxDecoration(shape: BoxShape.circle, color: step.color ?? c.solid),
                            child: Icon(step.icon, color: step.color == null ? c.onSolid : Cm.white, size: 22),
                          ),
                        ),
                      ),
                    ),
                  ),
                ),
              ],
            );
          },
        ),
      ),
    );
  }
}
