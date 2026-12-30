import 'dart:async';
import 'dart:math' as math;

import 'package:flutter/material.dart';
import 'package:flutter/semantics.dart';
import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/util/format.dart';
import '../../core/util/text_size.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/glass.dart';
import '../../core/widgets/media_cards.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import 'swipe_controller.dart';
import 'swipe_tutorial.dart';
import '../../core/theme/app_icons.dart';

/// Commit thresholds from the web (`motion/tokens.ts#swipe`): 120px (sideways, or up) or a 0.6px/ms flick.
const _commitDistance = 120.0;
const _commitVelocity = 600.0;
const _maxDragRotation = 8 * math.pi / 180;

/// The decision a drag points at (right: "bana göre", left: "bana göre değil", mostly upward: "sonra izle") and how
/// close (0–1) it is to committing.
(SwipeDecision?, double) _lean(Offset o) {
  if (o.dy < 0 && -o.dy > o.dx.abs()) return (SwipeDecision.watchlistAdded, (-o.dy / _commitDistance).clamp(0.0, 1.0));
  if (o.dx == 0) return (null, 0);
  return (o.dx > 0 ? SwipeDecision.liked : SwipeDecision.disliked, (o.dx.abs() / _commitDistance).clamp(0.0, 1.0));
}

/// How a decision looks and reads everywhere on this screen; [done] completes "<title> …" afterwards.
typedef _DecisionLook = ({IconData icon, Color color, String label, String done});

_DecisionLook _look(SwipeDecision decision) => switch (decision) {
  SwipeDecision.disliked => (icon: AppIcons.notForMe, color: Cm.no, label: 'Bana göre değil', done: 'bir daha önerilmeyecek'),
  SwipeDecision.watchlistAdded => (icon: AppIcons.watchlistOn, color: Cm.later, label: 'Sonra izle', done: 'listene eklendi'),
  SwipeDecision.liked => (icon: AppIcons.forMe, color: Cm.yes, label: 'Bana göre', done: 'zevkine işlendi'),
  SwipeDecision.watched => (icon: AppIcons.watched, color: Cm.ink, label: 'Zaten izledim', done: 'kütüphanene eklendi'),
};

class SwipeScreen extends StatefulWidget {
  const SwipeScreen({super.key});

  @override
  State<SwipeScreen> createState() => _SwipeScreenState();
}

class _SwipeScreenState extends State<SwipeScreen> with TickerProviderStateMixin {
  late final SwipeController _deck = SwipeController(AppScope.read(context))..start();
  late final AnimationController _anim = AnimationController(vsync: this);
  final _drag = ValueNotifier<Offset>(Offset.zero);
  Animation<Offset>? _flight;
  bool _busy = false;

  /// The latest decision, spelled out under the top row for a moment (longer when it asks "Sevdin mi?").
  final _result = ValueNotifier<Recommended?>(null);
  Timer? _resultTimer;

  @override
  void initState() {
    super.initState();
    _anim.addListener(() {
      if (_flight != null) _drag.value = _flight!.value;
    });
    // First visit: the gesture guide, once (skippable; reopened from "…" › Nasıl kullanılır?).
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final app = AppScope.read(context);
      if (!mounted || app.swipeTutorialSeen) return;
      app.swipeTutorialSeen = true;
      showSwipeTutorial(context);
    });
  }

  @override
  void dispose() {
    _anim.dispose();
    _deck.dispose();
    _drag.dispose();
    _resultTimer?.cancel();
    _result.dispose();
    super.dispose();
  }

  Future<void> _animateTo(Offset target, Duration duration, Curve curve) async {
    final d = Motion.of(context, duration);
    if (d == Duration.zero) {
      _drag.value = target;
      return;
    }
    _flight = Tween(begin: _drag.value, end: target).animate(CurvedAnimation(parent: _anim, curve: curve));
    _anim.duration = d;
    await _anim.forward(from: 0);
    _flight = null;
  }

  Future<void> _commit(SwipeDecision decision) async {
    if (_busy || _deck.top == null) return;
    _busy = true;
    HapticFeedback.lightImpact();
    final w = MediaQuery.sizeOf(context).width;
    final view = View.of(context);
    final target = switch (decision) {
      SwipeDecision.liked => Offset(w * 1.5, _drag.value.dy + 40),
      SwipeDecision.disliked => Offset(-w * 1.5, _drag.value.dy + 40),
      SwipeDecision.watchlistAdded => Offset(_drag.value.dx, -MediaQuery.sizeOf(context).height * 1.2),
      // Down towards "Filmlerim", where it now lives.
      SwipeDecision.watched => Offset(0, MediaQuery.sizeOf(context).height * 1.2),
    };
    // Leaving the tab pauses the animation; the decision is saved on time all the same.
    await Future.any([
      _animateTo(target, const Duration(milliseconds: 280), Motion.exit),
      Future<void>.delayed(const Duration(milliseconds: 400)),
    ]);
    if (!mounted) return;
    _anim.stop();
    _flight = null;
    final item = _deck.top!;
    final title = item.media.title;
    _result.value = item;
    _resultTimer?.cancel();
    _resultTimer = Timer(Duration(seconds: decision == SwipeDecision.watched ? 8 : 3), () => _result.value = null);
    _drag.value = Offset.zero;
    _busy = false;
    try {
      await _deck.decide(decision);
      SemanticsService.sendAnnouncement(view, '$title ${_look(decision).done}', TextDirection.ltr);
    } catch (e) {
      if (!mounted) return;
      if (identical(_result.value, item)) _result.value = null; // not saved: the card is back
      showError(context, e);
    }
  }

  void _onPanUpdate(DragUpdateDetails d) {
    final before = _lean(_drag.value);
    _drag.value += d.delta;
    final now = _lean(_drag.value);
    // A tick when letting go starts to count, so the threshold is felt as well as seen.
    if (now.$2 >= 1 && (before.$2 < 1 || before.$1 != now.$1)) HapticFeedback.selectionClick();
  }

  void _onPanEnd(DragEndDetails d) {
    final o = _drag.value;
    final v = d.velocity.pixelsPerSecond;
    final SwipeDecision? decision;
    if (_lean(o).$1 == SwipeDecision.watchlistAdded) {
      decision = -o.dy > _commitDistance || (v.dy < -_commitVelocity && -o.dy > 28) ? SwipeDecision.watchlistAdded : null;
    } else {
      final flick = v.dx.abs() > _commitVelocity && o.dx.abs() > 28;
      decision = o.dx.abs() > _commitDistance || flick ? ((flick ? v.dx : o.dx) > 0 ? SwipeDecision.liked : SwipeDecision.disliked) : null;
    }
    if (decision != null) {
      _commit(decision);
    } else {
      _animateTo(Offset.zero, const Duration(milliseconds: 320), Motion.emphasized);
    }
  }

  /// The compact alternative to gestures: every card action, undo and the guide in one list.
  Future<void> _showActions() async {
    final top = _deck.showSummary ? null : _deck.top;
    final action = await showCmSheet<VoidCallback>(
      context,
      title: 'İşlemler',
      subtitle: top?.media.title,
      builder: (sheet) => Column(
        children: [
          SegmentedControl<SwipeTypeFilter>(
            label: 'İçerik türü',
            expand: true,
            options: [for (final t in SwipeTypeFilter.values) (t, t.label)],
            value: _deck.type,
            onChanged: (t) {
              Navigator.pop(sheet);
              _deck.setType(t);
            },
          ),
          const SizedBox(height: 8),
          if (top != null) ...[
            for (final (d, hint) in const [
              (SwipeDecision.liked, 'Sağa kaydır'),
              (SwipeDecision.watchlistAdded, 'Yukarı kaydır'),
              (SwipeDecision.disliked, 'Sola kaydır'),
              (SwipeDecision.watched, 'Kütüphaneme ekle'),
            ])
              SheetRow(icon: _look(d).icon, label: _look(d).label, hint: hint, onTap: () => Navigator.pop(sheet, () => _commit(d))),
          ],
          if (_deck.last != null)
            SheetRow(icon: AppIcons.undo, label: 'Geri al', hint: _deck.last!.item.media.title, onTap: () => Navigator.pop(sheet, _undo)),
          SheetRow(icon: AppIcons.help, label: 'Nasıl kullanılır?', onTap: () => Navigator.pop(sheet, () => showSwipeTutorial(context))),
        ],
      ),
    );
    action?.call();
  }

  Future<void> _undo() async {
    try {
      final view = View.of(context);
      final title = _deck.last?.item.media.title;
      _result.value = null;
      await _deck.undo();
      // The card coming back is the visible confirmation; a snack bar here would cover its words.
      SemanticsService.sendAnnouncement(view, '${title ?? 'Son karar'} geri alındı', TextDirection.ltr);
    } catch (e) {
      if (mounted) showError(context, e);
    }
  }

  Future<void> _love() async {
    HapticFeedback.lightImpact();
    try {
      await _deck.toggleLoved();
    } catch (e) {
      if (mounted) showError(context, e);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    body: ListenableBuilder(
      listenable: _deck,
      builder: (context, _) {
        final insets = MediaQuery.paddingOf(context);
        final playing = !_deck.showSummary && !_deck.finished && _deck.deck.isNotEmpty;
        final header = Positioned(
          left: 12,
          right: 12,
          top: insets.top + 4,
          child: _Header(
            undoTitle: _deck.last?.item.media.title,
            onUndo: _undo,
            onMore: _showActions,
            onWatched: playing ? () => _commit(SwipeDecision.watched) : null,
            onArtwork: playing || context.cm.isDark,
          ),
        );
        if (!playing) {
          return Stack(
            fit: StackFit.expand,
            children: [
              Ambient(_deck.last?.item.media.backdropSmallUrl),
              Padding(padding: EdgeInsets.fromLTRB(Space.gutter, insets.top + 60, Space.gutter, insets.bottom + 12), child: _pause()),
              header,
            ],
          );
        }
        final large = isAccessibilityText(context);
        return OverStill(
          child: Stack(
            fit: StackFit.expand,
            children: [
              Positioned.fill(
                child: _Deck(
                  cards: _deck.deck.take(2).toList(),
                  drag: _drag,
                  textBottom: insets.bottom + 26,
                  textTop: insets.top + 60,
                  onPanUpdate: _busy ? null : _onPanUpdate,
                  onPanEnd: _busy ? null : _onPanEnd,
                  // The decisions as accessibility actions on the card itself (VoiceOver rotor / TalkBack actions).
                  actions: {
                    for (final d in SwipeDecision.values) CustomSemanticsAction(label: _look(d).label): () => _commit(d),
                    if (_deck.last != null) const CustomSemanticsAction(label: 'Son kararı geri al'): _undo,
                  },
                ),
              ),
              header,
              Positioned(
                left: 12,
                right: 12,
                top: insets.top + 60,
                child: ValueListenableBuilder(
                  valueListenable: _result,
                  builder: (context, item, _) {
                    final last = _deck.last;
                    final shown = item != null && last != null && identical(last.item, item) && !large;
                    return shown ? _ResultPill(key: const ValueKey('swipe-status'), record: last, onLove: _love) : const SizedBox.shrink();
                  },
                ),
              ),
            ],
          ),
        );
      },
    ),
  );

  /// Nothing to swipe right now: the summary, an error, or the first cards on their way.
  Widget _pause() {
    if (_deck.showSummary || _deck.finished) return _SessionSummary(deck: _deck, finished: _deck.finished && !_deck.showSummary);
    if (_deck.error != null) return ErrorState(error: _deck.error!, onRetry: _deck.retry, busy: _deck.loading);
    return const Center(child: SizedBox.square(dimension: 22, child: CircularProgressIndicator.adaptive(strokeWidth: 2)));
  }
}

/// The card in play over the next one, each a film from edge to edge.
class _Deck extends StatelessWidget {
  const _Deck({
    required this.cards,
    required this.drag,
    required this.textBottom,
    required this.textTop,
    required this.onPanUpdate,
    required this.onPanEnd,
    required this.actions,
  });
  final List<Recommended> cards;
  final ValueNotifier<Offset> drag;
  final double textBottom;
  final double textTop;
  final GestureDragUpdateCallback? onPanUpdate;
  final GestureDragEndCallback? onPanEnd;
  final Map<CustomSemanticsAction, VoidCallback> actions;

  @override
  Widget build(BuildContext context) {
    final top = cards.first;
    // Built once per card, not per frame of the drag.
    final card = _SwipeCard(key: ValueKey(top.media.id), item: top, textBottom: textBottom, textTop: textTop, actions: actions);
    final next = cards.length < 2
        ? null
        : _SwipeCard(key: ValueKey(cards[1].media.id), item: cards[1], textBottom: textBottom, textTop: textTop);
    return LayoutBuilder(
      builder: (context, box) => ValueListenableBuilder(
        valueListenable: drag,
        builder: (context, offset, _) {
          final lift = (offset.distance / 90).clamp(0.0, 1.0);
          final turn = (offset.dx / box.maxWidth) * _maxDragRotation * 2.2;
          final leaving = offset.dx.abs() > box.maxWidth;
          final angle = leaving ? turn.sign * 14 * math.pi / 180 : turn.clamp(-_maxDragRotation, _maxDragRotation);
          return Stack(
            fit: StackFit.expand,
            children: [
              if (next != null)
                Positioned.fill(
                  key: ValueKey('card-${cards[1].media.id}'),
                  child: ExcludeSemantics(
                    child: IgnorePointer(
                      // Only its picture, a little darker, until it is its turn.
                      child: DecoratedBox(
                        position: DecorationPosition.foreground,
                        decoration: BoxDecoration(color: Colors.black.withValues(alpha: 0.45 * (1 - lift))),
                        child: next,
                      ),
                    ),
                  ),
                ),
              Positioned.fill(
                key: ValueKey('card-${top.media.id}'),
                child: GestureDetector(
                  onTap: () => openMedia(context, top.media.id),
                  onPanUpdate: onPanUpdate,
                  onPanEnd: onPanEnd,
                  child: Transform.translate(
                    offset: offset,
                    child: Transform.rotate(
                      angle: angle,
                      alignment: const Alignment(0, 1.4),
                      child: DecoratedBox(
                        decoration: BoxDecoration(
                          borderRadius: BorderRadius.circular(54 * lift),
                          boxShadow: [BoxShadow(color: Colors.black.withValues(alpha: 0.55 * lift), blurRadius: 60)],
                        ),
                        child: ClipRRect(
                          borderRadius: BorderRadius.circular(54 * lift),
                          child: Stack(
                            fit: StackFit.expand,
                            children: [
                              card,
                              _Verdict(drag: offset, top: textTop),
                            ],
                          ),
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
    );
  }
}

/// Undo and the "…" menu on the left; "Zaten izledim" on the right, for a title seen before CineMatch.
class _Header extends StatelessWidget {
  const _Header({required this.undoTitle, required this.onUndo, required this.onMore, required this.onWatched, required this.onArtwork});
  final String? undoTitle;
  final VoidCallback onUndo;
  final VoidCallback onMore;
  final VoidCallback? onWatched;
  final bool onArtwork;

  @override
  Widget build(BuildContext context) => Row(
    children: [
      GlassIconButton(icon: AppIcons.more, label: 'Diğer işlemler', onArtwork: onArtwork, refract: true, onTap: onMore),
      const SizedBox(width: 8),
      if (undoTitle != null)
        GlassIconButton(icon: AppIcons.undo, label: 'Son kararı geri al: $undoTitle', onArtwork: onArtwork, refract: true, onTap: onUndo),
      const SizedBox(width: 8),
      Expanded(
        child: Align(
          alignment: Alignment.centerRight,
          child: onWatched == null
              ? null
              : Pressable(
                  onTap: onWatched,
                  semanticLabel: 'Zaten izledim',
                  excludeChildSemantics: true,
                  borderRadius: BorderRadius.circular(22),
                  child: SizedBox(
                    height: 44,
                    child: GlassSurface(
                      borderRadius: BorderRadius.circular(22),
                      overArtwork: true,
                      refract: true,
                      child: Padding(
                        padding: const EdgeInsets.symmetric(horizontal: 16),
                        child: FittedBox(
                          fit: BoxFit.scaleDown,
                          child: Row(
                            children: [
                              Icon(AppIcons.watched, size: 19, color: Cm.mediaFg),
                              const SizedBox(width: 8),
                              Text('Zaten izledim', style: CmType.label(Cm.mediaFg, size: 14.5, weight: FontWeight.w600)),
                            ],
                          ),
                        ),
                      ),
                    ),
                  ),
                ),
        ),
      ),
    ],
  );
}

/// What the last decision did; after "Zaten izledim" it asks the one question that matters.
class _ResultPill extends StatelessWidget {
  const _ResultPill({super.key, required this.record, required this.onLove});
  final SwipeRecord record;
  final VoidCallback onLove;

  @override
  Widget build(BuildContext context) {
    final asks = record.decision == SwipeDecision.watched;
    final look = _look(record.decision);
    return Align(
      alignment: Alignment.topCenter,
      child: GlassSurface(
        borderRadius: BorderRadius.circular(24),
        overArtwork: true,
        child: Padding(
          padding: EdgeInsets.fromLTRB(9, asks ? 4 : 8, asks ? 4 : 18, asks ? 4 : 8),
          child: Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              Container(
                width: 30,
                height: 30,
                decoration: BoxDecoration(shape: BoxShape.circle, color: look.color),
                child: Icon(look.icon, size: 16, color: Cm.white),
              ),
              const SizedBox(width: 11),
              // Screen readers hear this as an announcement after each decision.
              Flexible(
                child: ExcludeSemantics(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        record.item.media.title,
                        style: CmType.label(Cm.mediaFg, size: 14, weight: FontWeight.w600),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                      Text(look.done, style: CmType.label(Cm.mediaMuted, size: 13), maxLines: 1, overflow: TextOverflow.ellipsis),
                    ],
                  ),
                ),
              ),
              if (asks) ...[
                const SizedBox(width: 14),
                Pressable(
                  onTap: onLove,
                  semanticLabel: 'Sevdin mi? ${record.item.media.title}',
                  toggled: record.loved,
                  excludeChildSemantics: true,
                  borderRadius: BorderRadius.circular(22),
                  child: Container(
                    height: 44,
                    padding: const EdgeInsets.symmetric(horizontal: 16),
                    decoration: BoxDecoration(
                      color: record.loved ? Cm.white : Cm.white.withValues(alpha: 0.16),
                      borderRadius: BorderRadius.circular(22),
                    ),
                    child: Row(
                      children: [
                        Icon(record.loved ? AppIcons.likeOn : AppIcons.like, size: 18, color: record.loved ? Cm.ink : Cm.white),
                        const SizedBox(width: 7),
                        Text(
                          record.loved ? 'Sevdin' : 'Sevdin mi?',
                          style: CmType.label(record.loved ? Cm.ink : Cm.white, size: 14, weight: FontWeight.w600),
                        ),
                      ],
                    ),
                  ),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

class _SwipeCard extends StatelessWidget {
  const _SwipeCard({super.key, required this.item, required this.textBottom, required this.textTop, this.actions});
  final Recommended item;

  /// The area the words may use: above the tab bar, below the top row.
  final double textBottom;
  final double textTop;
  final Map<CustomSemanticsAction, VoidCallback>? actions;

  @override
  Widget build(BuildContext context) {
    final m = item.media;
    final large = isAccessibilityText(context);
    return Semantics(
      label:
          '${m.title}, ${formatMeta(m)}, yüzde ${item.match.percent} uygun. '
          'Sağa kaydır: bana göre, sola: bana göre değil, yukarı: sonra izle. Dokununca detayları açılır.',
      container: true,
      excludeSemantics: true,
      customSemanticsActions: actions,
      child: Stack(
        fit: StackFit.expand,
        children: [
          Still(m),
          const DecoratedBox(
            decoration: BoxDecoration(
              gradient: LinearGradient(
                begin: Alignment.topCenter,
                end: Alignment.bottomCenter,
                stops: [0, 0.16, 0.44, 0.8, 1],
                colors: [Color(0x59000000), Color(0x00000000), Color(0x00000000), Color(0xCC000000), Color(0xE6000000)],
              ),
            ),
          ),
          Positioned(
            left: 24,
            right: 24,
            top: textTop,
            bottom: textBottom,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.end,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Flexible(
                  child: Text(
                    m.title,
                    textScaler: displayScaler(context),
                    style: CmType.display(heroSize(m.title, max: 40), color: Cm.mediaFg).copyWith(shadows: _halo),
                    maxLines: 3,
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
                const SizedBox(height: 8),
                Flexible(
                  child: Text(
                    [formatMeta(m), 'sana %${item.match.percent} uygun'].where((x) => x.isNotEmpty).join(' · '),
                    style: CmType.label(Cm.mediaFg, size: 16).copyWith(shadows: _halo),
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
                if (!large && item.match.reason != null) ...[
                  const SizedBox(height: 6),
                  Flexible(
                    child: Text(
                      reasonText(item.match.reason!, MatchConfidence.high),
                      style: CmType.label(Cm.mediaMuted, size: 14.5, weight: FontWeight.w400).copyWith(shadows: _halo),
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                ],
              ],
            ),
          ),
        ],
      ),
    );
  }
}

const _halo = [Shadow(color: Color(0x66000000), blurRadius: 14)];

/// What letting go will do, stamped on the card itself: green on the way right, red on the way left, blue upwards. The
/// colour floods in from the side that stays in view, the stamp sits there at a tilt, and it jumps once the drag counts.
class _Verdict extends StatelessWidget {
  const _Verdict({required this.drag, required this.top});
  final Offset drag;

  /// Below the header, so the stamp never runs under its buttons.
  final double top;

  @override
  Widget build(BuildContext context) {
    final (lean, strength) = _lean(drag);
    if (lean == null || strength < 0.04) return const SizedBox.shrink();
    final look = _look(lean);
    final from = switch (lean) {
      SwipeDecision.liked => Alignment.topLeft,
      SwipeDecision.disliked => Alignment.topRight,
      _ => Alignment.bottomCenter,
    };
    final up = lean == SwipeDecision.watchlistAdded;
    final ink = Curves.easeOut.transform(strength);
    final counts = strength >= 1;
    final stamp = Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: up ? CrossAxisAlignment.center : (from.x < 0 ? CrossAxisAlignment.start : CrossAxisAlignment.end),
      children: [
        Container(
          width: 112,
          height: 112,
          decoration: BoxDecoration(
            shape: BoxShape.circle,
            color: counts ? Cm.white : look.color,
            boxShadow: const [BoxShadow(color: Color(0x40000000), blurRadius: 26, offset: Offset(0, 8))],
          ),
          child: Icon(look.icon, size: 58, color: counts ? look.color : Cm.white),
        ),
        const SizedBox(height: 12),
        Text(
          look.label,
          style: CmType.display(27, color: Cm.white).copyWith(shadows: _halo),
        ),
      ],
    );
    return IgnorePointer(
      child: ExcludeSemantics(
        child: DecoratedBox(
          decoration: BoxDecoration(
            gradient: LinearGradient(
              begin: from,
              end: -from,
              stops: const [0, 0.42, 1],
              colors: [
                for (final a in const [0.86, 0.46, 0.06]) look.color.withValues(alpha: a * ink),
              ],
            ),
          ),
          child: Padding(
            padding: EdgeInsets.fromLTRB(26, top + 26, 26, 0),
            child: Align(
              alignment: up ? const Alignment(0, -0.1) : from,
              child: Transform.rotate(
                angle: from.x * 12 * math.pi / 180,
                child: Transform.scale(
                  key: const ValueKey('swipe-intent'),
                  alignment: up ? Alignment.center : from,
                  scale: Motion.reduced(context) ? 1 : 0.55 + 0.45 * ink,
                  child: AnimatedScale(
                    scale: counts ? 1.1 : 1,
                    duration: Motion.of(context, Motion.fast),
                    curve: Curves.easeOutBack,
                    child: Opacity(
                      opacity: (strength * 1.8).clamp(0.0, 1.0),
                      child: MediaQuery.withClampedTextScaling(maxScaleFactor: 1.2, child: stamp),
                    ),
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _SessionSummary extends StatefulWidget {
  const _SessionSummary({required this.deck, required this.finished});
  final SwipeController deck;
  final bool finished;

  @override
  State<_SessionSummary> createState() => _SessionSummaryState();
}

class _SessionSummaryState extends State<_SessionSummary> {
  /// A bonus on top of the summary: when it fails, the summary simply goes without.
  late final Future<List<Recommended>> _suggestions = widget.finished
      ? Future.value(const [])
      : widget.deck.suggestions().catchError((Object _) => const <Recommended>[]);

  @override
  Widget build(BuildContext context) {
    final deck = widget.deck;
    final finished = widget.finished;
    final first = deck.firstSummary;
    final likes = first ? deck.bestLikes : const <Recommended>[];
    final c = context.cm;
    final (title, body) = progressCopy(deck.confidence);
    final recent = deck.history.reversed.take(6).toList();
    return Container(
      padding: const EdgeInsets.fromLTRB(22, 22, 22, 18),
      decoration: BoxDecoration(
        color: c.surface.withValues(alpha: 0.85),
        borderRadius: BorderRadius.circular(Radii.poster),
        border: Border.all(color: c.line),
      ),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Flexible(
            child: SingleChildScrollView(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Eyebrow(finished ? 'Bu turluk bu kadar' : 'Oturum özeti'),
                  const SizedBox(height: 10),
                  // Inside the summary card: gutter 20 + card padding 22 on each side.
                  first
                      ? const EditorialHeader(inset: 84, title: 'Seni tanımaya', accent: 'başladım.', size: 34)
                      : EditorialHeader(inset: 84, title: '${deck.history.length} yapım', accent: 'değerlendirdin.', size: 34),
                  const SizedBox(height: 18),
                  Row(
                    children: [
                      for (final (d, label) in const [
                        (SwipeDecision.liked, 'sana göre'),
                        (SwipeDecision.watchlistAdded, 'listende'),
                        (SwipeDecision.watched, 'izlemişsin'),
                      ])
                        _Stat(icon: _look(d).icon, value: deck.count(d), label: label),
                    ],
                  ),
                  if (likes.isNotEmpty) ...[
                    const SizedBox(height: 20),
                    Text('En çok sana göre olanlar', style: CmType.label(c.fgMuted, size: 13)),
                    const SizedBox(height: 10),
                    _SummaryPosters(items: likes),
                  ] else if (recent.isNotEmpty) ...[
                    const SizedBox(height: 20),
                    Text('Son değerlendirdiklerin', style: CmType.label(c.fgMuted, size: 13)),
                    const SizedBox(height: 10),
                    SizedBox(
                      height: 84,
                      child: ListView.separated(
                        scrollDirection: Axis.horizontal,
                        itemCount: recent.length,
                        separatorBuilder: (_, _) => const SizedBox(width: 8),
                        itemBuilder: (context, i) => _Thumb(record: recent[i]),
                      ),
                    ),
                  ],
                  FutureBuilder(
                    future: _suggestions,
                    builder: (context, picks) => picks.data?.isEmpty ?? true
                        ? const SizedBox.shrink()
                        : Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              const SizedBox(height: 20),
                              Text('Şimdi sana bunlar', style: CmType.label(c.fgMuted, size: 13)),
                              const SizedBox(height: 10),
                              _SummaryPosters(items: picks.data!, percent: true),
                            ],
                          ),
                  ),
                  const SizedBox(height: 20),
                  Text(title, style: CmType.label(c.fg, size: 15, weight: FontWeight.w600)),
                  const SizedBox(height: 4),
                  Text(body, style: CmType.body(c.fgMuted, size: 14)),
                  const SizedBox(height: 18),
                  CmButton(
                    label: 'Listeme git',
                    variant: ButtonVariant.outline,
                    expand: true,
                    onPressed: () => context.go('/library?view=watchlist'),
                  ),
                ],
              ),
            ),
          ),
          const SizedBox(height: 14),
          // Outside the scroll area: the way on is always in sight.
          if (!finished)
            CmButton(label: 'Devam et', icon: AppIcons.forward, expand: true, onPressed: deck.continueAfterSummary)
          else
            CmButton(label: 'Keşfet’te devam et', icon: AppIcons.discover(), expand: true, onPressed: () => context.go('/discover')),
        ],
      ),
    );
  }
}

/// Three small posters across; tapping one opens the title.
class _SummaryPosters extends StatelessWidget {
  const _SummaryPosters({required this.items, this.percent = false});
  final List<Recommended> items;
  final bool percent;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        for (var i = 0; i < 3; i++) ...[
          if (i > 0) const SizedBox(width: 10),
          Expanded(
            child: i >= items.length
                ? const SizedBox.shrink()
                : Pressable(
                    onTap: () => openMedia(context, items[i].media.id),
                    semanticLabel: '${items[i].media.title}${percent ? ', yüzde ${items[i].match.percent} sana uygun' : ''}',
                    excludeChildSemantics: true,
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        AspectRatio(
                          aspectRatio: 2 / 3,
                          child: ClipRRect(
                            borderRadius: BorderRadius.circular(10),
                            child: Artwork(items[i].media.posterSmallUrl, cacheWidth: 240),
                          ),
                        ),
                        const SizedBox(height: 6),
                        Text(items[i].media.title, style: CmType.label(c.fg, size: 12.5), maxLines: 2, overflow: TextOverflow.ellipsis),
                        if (percent) Text('%${items[i].match.percent} uygun', style: CmType.number(c.fgMuted, size: 12.5)),
                      ],
                    ),
                  ),
          ),
        ],
      ],
    );
  }
}

class _Stat extends StatelessWidget {
  const _Stat({required this.icon, required this.value, required this.label});
  final IconData icon;
  final int value;
  final String label;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Expanded(
      child: Semantics(
        label: '$value $label',
        excludeSemantics: true,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Icon(icon, size: 15, color: c.fg),
                const SizedBox(width: 6),
                Text('$value', style: CmType.display(22, color: c.fg)),
              ],
            ),
            Text(label, style: CmType.meta(c.fgMuted, size: 12)),
          ],
        ),
      ),
    );
  }
}

class _Thumb extends StatelessWidget {
  const _Thumb({required this.record});
  final SwipeRecord record;

  @override
  Widget build(BuildContext context) {
    final look = _look(record.decision);
    return Pressable(
      onTap: () => openMedia(context, record.item.media.id),
      semanticLabel: '${record.item.media.title} ${look.done}',
      excludeChildSemantics: true,
      child: SizedBox(
        width: 56,
        child: Stack(
          children: [
            Positioned.fill(
              child: ClipRRect(borderRadius: BorderRadius.circular(8), child: Artwork(record.item.media.posterSmallUrl, cacheWidth: 120)),
            ),
            Positioned(
              right: 4,
              bottom: 4,
              child: Container(
                width: 20,
                height: 20,
                decoration: BoxDecoration(shape: BoxShape.circle, color: look.color),
                child: Icon(look.icon, size: 12, color: Cm.white),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
