import 'dart:math' as math;
import 'dart:ui' show ImageFilter, TileMode;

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

/// The decision a drag points at (right: liked, left: disliked, mostly upward: watched) and how close (0–1) it is
/// to committing.
(SwipeDecision?, double) _lean(Offset o) {
  if (o.dy < 0 && -o.dy > o.dx.abs()) return (SwipeDecision.watched, (-o.dy / _commitDistance).clamp(0.0, 1.0));
  if (o.dx == 0) return (null, 0);
  return (o.dx > 0 ? SwipeDecision.liked : SwipeDecision.disliked, (o.dx.abs() / _commitDistance).clamp(0.0, 1.0));
}

/// How a decision looks and reads everywhere on this screen: badge on the card, direction row, result line.
/// [outcome] says what letting go will do; [done] completes "<title> …" afterwards.
/// [sign] marks what counts for (+) or against (−) a title.
typedef _DecisionLook = ({Color color, IconData icon, String? sign, IconData? arrow, String label, String outcome, String done});

_DecisionLook _look(SwipeDecision decision) => switch (decision) {
  SwipeDecision.disliked => (
    color: Cm.dislike,
    icon: AppIcons.dislikeOn,
    sign: '−',
    arrow: AppIcons.towardLeft,
    label: 'Beğenmedim',
    outcome: 'Bir daha önerilmez, türü önerilmeye devam eder',
    done: 'bir daha önerilmeyecek',
  ),
  SwipeDecision.watched => (
    color: Cm.star,
    icon: AppIcons.watched,
    sign: null,
    arrow: AppIcons.towardUp,
    label: 'İzledim',
    outcome: 'İzlediklerine eklenir',
    done: 'izlediklerine eklendi',
  ),
  SwipeDecision.liked => (
    color: Cm.like,
    icon: AppIcons.likeOn,
    sign: '+',
    arrow: AppIcons.towardRight,
    label: 'Beğendim',
    outcome: 'Beğendiklerine eklenir, benzerleri öne çıkar',
    done: 'beğendiklerine eklendi',
  ),
  SwipeDecision.watchlistAdded => (
    color: Cm.watchlist,
    icon: AppIcons.add,
    sign: null,
    arrow: null,
    label: 'İzleme listesine ekle',
    outcome: 'İzleme listene eklenir',
    done: 'izleme listene eklendi',
  ),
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

  /// The latest decision, spelled out under the card until it is undone or the next one replaces it.
  final _result = ValueNotifier<SwipeRecord?>(null);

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
      SwipeDecision.watched || SwipeDecision.watchlistAdded => Offset(_drag.value.dx, -MediaQuery.sizeOf(context).height),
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
    _result.value = SwipeRecord(item, decision);
    _drag.value = Offset.zero;
    _busy = false;
    try {
      await _deck.decide(decision);
      SemanticsService.sendAnnouncement(view, '$title ${_look(decision).done}', TextDirection.ltr);
    } catch (e) {
      if (!mounted) return;
      if (identical(_result.value?.item, item)) _result.value = null; // not saved: the card is back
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
    if (_lean(o).$1 == SwipeDecision.watched) {
      decision = -o.dy > _commitDistance || (v.dy < -_commitVelocity && -o.dy > 28) ? SwipeDecision.watched : null;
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
          if (top != null) ...[
            for (final (d, hint) in const [
              (SwipeDecision.liked, 'Sağa kaydır'),
              (SwipeDecision.watched, 'Yukarı kaydır'),
              (SwipeDecision.disliked, 'Sola kaydır'),
              (SwipeDecision.watchlistAdded, 'Sonra izlemek için sakla'),
            ])
              _MenuRow(icon: _look(d).icon, color: _look(d).color, label: _look(d).label, hint: hint, onTap: () => _commit(d)),
          ],
          if (_deck.last != null) _MenuRow(icon: AppIcons.undo, label: 'Geri al', hint: _deck.last!.item.media.title, onTap: _undo),
          _MenuRow(icon: AppIcons.help, label: 'Nasıl kullanılır?', onTap: () => showSwipeTutorial(context)),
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
      // The card coming back is the visible confirmation; a snack bar here would cover the action buttons.
      SemanticsService.sendAnnouncement(view, '${title ?? 'Son karar'} geri alındı', TextDirection.ltr);
    } catch (e) {
      if (mounted) showError(context, e);
    }
  }

  @override
  Widget build(BuildContext context) {
    final top = MediaQuery.paddingOf(context).top;
    final bottom = MediaQuery.paddingOf(context).bottom;
    return Scaffold(
      body: ListenableBuilder(
        listenable: _deck,
        builder: (context, _) => Stack(
          children: [
            // Faint ambient backdrop from the current card (artwork carries the colour).
            Positioned.fill(child: _Ambient(url: _deck.top?.media.backdropSmallUrl)),
            Padding(
              padding: EdgeInsets.fromLTRB(Space.gutter, top + 8, Space.gutter, bottom + 12),
              child: Column(
                children: [
                  _Header(deck: _deck, onUndo: _undo, onMore: _showActions),
                  const SizedBox(height: 14),
                  // Swipe the card or tap a direction under it; the "…" menu and accessibility actions do the same.
                  Expanded(child: _body(context)),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _body(BuildContext context) {
    if (_deck.showSummary || _deck.finished) {
      return _SessionSummary(deck: _deck, finished: _deck.finished && !_deck.showSummary);
    }
    if (_deck.deck.isEmpty) {
      if (_deck.error != null) return ErrorState(error: _deck.error!, onRetry: _deck.retry, busy: _deck.loading);
      return const Center(child: SizedBox.square(dimension: 22, child: CircularProgressIndicator.adaptive(strokeWidth: 2)));
    }
    return LayoutBuilder(
      builder: (context, box) {
        // Accessibility text on a small phone: the card needs all the height; the "…" menu lists the decisions.
        if (isAccessibilityText(context) && box.maxHeight < 460) return _cards();
        return Column(
          children: [
            Expanded(child: _cards()),
            const SizedBox(height: 24), // the waiting cards peek out below the top one
            _StatusLine(drag: _drag, result: _result),
            const SizedBox(height: 8),
            _Directions(drag: _drag, onDecide: _commit),
          ],
        );
      },
    );
  }

  Widget _cards() {
    return LayoutBuilder(
      builder: (context, box) {
        final compact = box.maxHeight < 440;
        final cards = _deck.deck.take(3).toList();
        return ValueListenableBuilder(
          valueListenable: _drag,
          builder: (context, offset, _) {
            final (lean, progress) = _lean(offset);
            return Stack(
              clipBehavior: Clip.none,
              children: [
                for (var i = cards.length - 1; i >= 1; i--) _waiting(cards[i], i, progress, compact),
                _topCard(context, cards.first, offset, box, compact),
                // Not on the card: a sideways drag would carry it off the screen just when it matters.
                if (lean != null)
                  Positioned.fill(
                    child: IgnorePointer(
                      child: ExcludeSemantics(
                        child: Align(
                          alignment: const Alignment(0, -0.35),
                          child: Opacity(
                            opacity: (progress * 1.6).clamp(0.0, 1.0),
                            child: Column(
                              key: const ValueKey('swipe-intent'),
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                if (!compact && !Motion.reduced(context)) ...[
                                  _IntentStamp(look: _look(lean), strength: progress),
                                  const SizedBox(height: 14),
                                ],
                                _IntentBadge(look: _look(lean), armed: progress >= 1),
                              ],
                            ),
                          ),
                        ),
                      ),
                    ),
                  ),
              ],
            );
          },
        );
      },
    );
  }

  /// Waiting cards sit behind, slightly smaller and dimmed; the next one rises as the drag progresses.
  Widget _waiting(Recommended item, int depth, double progress, bool compact) {
    final rise = depth == 1 ? progress : 0.0;
    final scale = (depth == 1 ? 0.94 : 0.88) + rise * 0.06;
    final dy = (depth == 1 ? 14.0 : 26.0) * (1 - rise);
    return Positioned.fill(
      child: IgnorePointer(
        child: ExcludeSemantics(
          child: Transform.translate(
            offset: Offset(0, dy),
            child: Transform.scale(
              scale: scale,
              alignment: Alignment.bottomCenter,
              child: Opacity(
                opacity: depth == 1 ? 0.55 + rise * 0.45 : 0.3,
                child: _SwipeCard(item: item, compact: compact, interactive: false),
              ),
            ),
          ),
        ),
      ),
    );
  }

  Widget _topCard(BuildContext context, Recommended item, Offset offset, BoxConstraints box, bool compact) {
    final rotation = (offset.dx / box.maxWidth) * _maxDragRotation * 2.2;
    final exiting = offset.dx.abs() > box.maxWidth;
    final angle = exiting ? rotation.sign * 16 * math.pi / 180 : rotation.clamp(-_maxDragRotation, _maxDragRotation);
    return Positioned.fill(
      child: GestureDetector(
        onPanUpdate: _busy ? null : _onPanUpdate,
        onPanEnd: _busy ? null : _onPanEnd,
        child: Transform.translate(
          offset: offset,
          child: Transform.rotate(
            angle: angle,
            alignment: const Alignment(0, 1.4),
            // The swipe decisions as accessibility actions on the card itself (VoiceOver rotor / TalkBack actions).
            child: _SwipeCard(
              item: item,
              compact: compact,
              interactive: true,
              drag: offset,
              actions: {
                for (final d in SwipeDecision.values) CustomSemanticsAction(label: _look(d).label): () => _commit(d),
                if (_deck.last != null) const CustomSemanticsAction(label: 'Son kararı geri al'): _undo,
              },
            ),
          ),
        ),
      ),
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.deck, required this.onUndo, required this.onMore});
  final SwipeController deck;
  final VoidCallback onUndo;
  final VoidCallback onMore;

  @override
  Widget build(BuildContext context) {
    final title = Semantics(header: true, child: const Eyebrow('Film kaydır'));
    // Undo sits next to the title, always in the same place, so a mistaken swipe is one tap away.
    final undo = deck.last == null ? null : _UndoPill(title: deck.last!.item.media.title, onTap: onUndo);
    final more = Tooltip(
      message: 'Diğer işlemler',
      excludeFromSemantics: true,
      child: GlassIconButton(icon: AppIcons.more, label: 'Diğer işlemler', onArtwork: false, onTap: onMore),
    );
    final type = SegmentedControl<SwipeTypeFilter>(
      label: 'İçerik türü',
      expand: true,
      options: [for (final t in SwipeTypeFilter.values) (t, t.label)],
      value: deck.type,
      onChanged: deck.setType,
    );
    // Accessibility sizes: title, "…" and ring share a row; undo gets a line of its own.
    if (isAccessibilityText(context)) {
      return Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              Expanded(child: title),
              more,
              const SizedBox(width: 8),
              _SessionRing(count: deck.history.length),
            ],
          ),
          if (undo != null) ...[const SizedBox(height: 8), Align(alignment: Alignment.centerLeft, child: undo)],
          const SizedBox(height: 8),
          type,
        ],
      );
    }
    return Row(
      crossAxisAlignment: CrossAxisAlignment.end,
      children: [
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              SizedBox(
                height: 44,
                child: Row(
                  children: [
                    Expanded(child: title),
                    if (undo != null) ...[undo, const SizedBox(width: 4)],
                    more,
                  ],
                ),
              ),
              const SizedBox(height: 8),
              type,
            ],
          ),
        ),
        const SizedBox(width: 14),
        _SessionRing(count: deck.history.length),
      ],
    );
  }
}

class _UndoPill extends StatelessWidget {
  const _UndoPill({required this.title, required this.onTap});
  final String title;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Tooltip(
      message: 'Son kararı geri al',
      excludeFromSemantics: true,
      child: Pressable(
        onTap: onTap,
        semanticLabel: 'Son kararı geri al: $title',
        excludeChildSemantics: true,
        borderRadius: BorderRadius.circular(22),
        child: Container(
          constraints: const BoxConstraints(minHeight: 40),
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(22),
            border: Border.all(color: c.lineStrong),
          ),
          child: Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              Icon(AppIcons.undo, size: 16, color: c.fg),
              const SizedBox(width: 6),
              Flexible(child: Text('Geri al', style: CmType.label(c.fg, size: 13.5))),
            ],
          ),
        ),
      ),
    );
  }
}

/// One row of the actions sheet: tinted icon, label and (optionally) the gesture that does the same.
class _MenuRow extends StatelessWidget {
  const _MenuRow({required this.icon, required this.label, required this.onTap, this.color, this.hint});
  final IconData icon;
  final String label;
  final VoidCallback onTap;
  final Color? color;
  final String? hint;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final tint = color ?? c.fg;
    return Pressable(
      onTap: () => Navigator.pop(context, onTap),
      semanticLabel: hint == null ? label : '$label. $hint',
      excludeChildSemantics: true,
      child: Container(
        constraints: const BoxConstraints(minHeight: 56),
        padding: const EdgeInsets.symmetric(vertical: 10),
        decoration: BoxDecoration(
          border: Border(bottom: BorderSide(color: c.line)),
        ),
        child: Row(
          children: [
            Container(
              width: 36,
              height: 36,
              decoration: BoxDecoration(shape: BoxShape.circle, color: tint.withValues(alpha: 0.14)),
              child: Icon(icon, size: 18, color: tint),
            ),
            const SizedBox(width: 14),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(label, style: CmType.label(c.fg, size: 16, weight: FontWeight.w600)),
                  if (hint != null) Text(hint!, style: CmType.meta(c.fgMuted)),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

/// Decorative thin green circle with the session count (no progress semantics; the count is the information).
class _SessionRing extends StatelessWidget {
  const _SessionRing({required this.count});
  final int count;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final digits = '$count'.length;
    return Semantics(
      label: 'Bu oturumda $count değerlendirme',
      excludeSemantics: true,
      child: Container(
        width: 64,
        height: 64,
        decoration: BoxDecoration(
          shape: BoxShape.circle,
          border: Border.all(color: Cm.like.withValues(alpha: 0.75), width: 1.5),
        ),
        padding: const EdgeInsets.all(6),
        child: FittedBox(
          child: Column(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Text('$count', style: CmType.number(c.fg, size: digits > 2 ? 16 : 20)),
              Text('değerlendirme', style: CmType.meta(c.fgMuted, size: 8.5)),
            ],
          ),
        ),
      ),
    );
  }
}

class _Ambient extends StatelessWidget {
  const _Ambient({this.url});
  final String? url;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return IgnorePointer(
      child: AnimatedSwitcher(
        duration: Motion.of(context, Motion.crossfade),
        child: Stack(
          key: ValueKey(url),
          fit: StackFit.expand,
          children: [
            Opacity(
              opacity: c.isDark ? 0.22 : 0.12,
              child: ImageFiltered(imageFilter: _blur, child: Artwork(url, cacheWidth: 300)),
            ),
            DecoratedBox(
              decoration: BoxDecoration(
                gradient: LinearGradient(
                  begin: Alignment.topCenter,
                  end: Alignment.bottomCenter,
                  colors: [c.canvas.withValues(alpha: 0.6), c.canvas],
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

final _blur = ImageFilter.blur(sigmaX: 40, sigmaY: 40, tileMode: TileMode.decal);

class _SwipeCard extends StatelessWidget {
  const _SwipeCard({required this.item, required this.compact, required this.interactive, this.drag = Offset.zero, this.actions});
  final Recommended item;
  final bool compact;
  final bool interactive;
  final Offset drag;
  final Map<CustomSemanticsAction, VoidCallback>? actions;

  @override
  Widget build(BuildContext context) {
    final m = item.media;
    final (lean, strength) = _lean(drag);
    final large = isAccessibilityText(context);
    return Semantics(
      label:
          '${m.title}, ${formatMeta(m)}, ${item.match.percent} yüzde uygun. '
          'Sağa kaydır: beğendim, sola: beğenmedim, yukarı: izledim.',
      container: true,
      customSemanticsActions: actions,
      child: Container(
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(Radii.poster),
          border: Border.all(color: Cm.mediaLine.withValues(alpha: 0.18)),
          boxShadow: const [BoxShadow(color: Color(0x99000000), blurRadius: 30, offset: Offset(0, 18), spreadRadius: -12)],
        ),
        clipBehavior: Clip.antiAlias,
        child: Stack(
          fit: StackFit.expand,
          children: [
            Artwork(m.posterUrl, alignment: const Alignment(0, -0.35)),
            Scrim(stops: large ? const [0, 0.7, 1] : const [0, 0.48, 0.8], strength: 1),
            const Scrim(from: Alignment.topCenter, to: Alignment.bottomCenter, stops: [0, 0.16, 0.3], strength: 0.55),
            // Drag feedback on the card itself; the decision in words stays put above the deck (see [_IntentBadge]).
            if (lean != null && strength > 0) _EdgeTint(lean: lean, strength: strength),
            if (large)
              _largeText(context)
            else
              Positioned(
                left: 16,
                top: 16,
                right: 16,
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Expanded(child: GenreLine(m.genres.take(2), size: 13.5)),
                    if (m.rating != null)
                      Column(
                        crossAxisAlignment: CrossAxisAlignment.end,
                        children: [
                          RatingBadge(m.rating!.value, color: Cm.mediaFg, size: 17),
                          Text('(${m.rating!.source})', style: CmType.meta(Cm.mediaMuted, size: 11.5)),
                        ],
                      ),
                  ],
                ),
              ),
            if (!large)
              Positioned(
                left: 18,
                right: 18,
                bottom: 16,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      m.title,
                      textScaler: displayScaler(context),
                      style: CmType.display(compact ? 24 : 28, color: Cm.mediaFg),
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                    ),
                    const SizedBox(height: 6),
                    Row(
                      children: [
                        Expanded(child: Text(formatMeta(m), style: CmType.meta(Cm.mediaMuted, size: 14))),
                        if (interactive)
                          CmButton(
                            label: 'Detaylar',
                            icon: AppIcons.open,
                            variant: ButtonVariant.media,
                            size: ButtonSize.sm,
                            semanticLabel: '${m.title} detayları',
                            onPressed: () => openMedia(context, m.id),
                          ),
                      ],
                    ),
                    if (!compact && item.overview != null) ...[
                      const SizedBox(height: 8),
                      Text(
                        item.overview!,
                        style: CmType.body(Cm.mediaMuted, size: 14, height: 1.42),
                        maxLines: 2,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ],
                    const SizedBox(height: 12),
                    _MatchPanel(match: item.match, compact: compact),
                  ],
                ),
              ),
          ],
        ),
      ),
    );
  }

  /// Accessibility text sizes: one column from the top of the card down (nothing layered over anything else). Texts
  /// give way before "Detaylar", which always stays whole; the full information is on the detail page and in the
  /// card's spoken label.
  Widget _largeText(BuildContext context) {
    final m = item.media;
    return Positioned.fill(
      left: 16,
      right: 16,
      top: 16,
      bottom: 16,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        mainAxisAlignment: MainAxisAlignment.end,
        children: [
          Flexible(
            child: Text(
              m.title,
              textScaler: displayScaler(context),
              style: CmType.display(28, color: Cm.mediaFg),
              maxLines: 3,
              overflow: TextOverflow.ellipsis,
            ),
          ),
          const SizedBox(height: 6),
          Flexible(
            child: Text(formatMeta(m), style: CmType.meta(Cm.mediaMuted, size: 14), maxLines: 2, overflow: TextOverflow.ellipsis),
          ),
          const SizedBox(height: 6),
          Flexible(
            child: Text(
              '%${item.match.percent} sana uygun',
              style: CmType.label(Cm.match, size: 15, weight: FontWeight.w600),
              maxLines: 2,
              overflow: TextOverflow.ellipsis,
            ),
          ),
          if (interactive) ...[
            const SizedBox(height: 10),
            CmButton(
              label: 'Detaylar',
              icon: AppIcons.open,
              variant: ButtonVariant.media,
              size: ButtonSize.sm,
              semanticLabel: '${m.title} detayları',
              onPressed: () => openMedia(context, m.id),
            ),
          ],
        ],
      ),
    );
  }
}

class _EdgeTint extends StatelessWidget {
  const _EdgeTint({required this.lean, required this.strength});
  final SwipeDecision lean;
  final double strength;

  @override
  Widget build(BuildContext context) {
    final color = _look(lean).color;
    final edge = switch (lean) {
      SwipeDecision.liked => Alignment.centerRight,
      SwipeDecision.disliked => Alignment.centerLeft,
      SwipeDecision.watched || SwipeDecision.watchlistAdded => Alignment.topCenter,
    };
    return IgnorePointer(
      child: DecoratedBox(
        decoration: BoxDecoration(
          gradient: LinearGradient(
            begin: edge,
            end: -edge,
            colors: [
              color.withValues(alpha: 0.62 * strength),
              color.withValues(alpha: 0.18 * strength),
            ],
            stops: const [0, 0.7],
          ),
        ),
      ),
    );
  }
}

/// The decision as a sign over the deck: a disc in its colour that grows with the drag and is full size once letting go counts.
class _IntentStamp extends StatelessWidget {
  const _IntentStamp({required this.look, required this.strength});
  final _DecisionLook look;
  final double strength;

  @override
  Widget build(BuildContext context) => Transform.scale(
    scale: 0.55 + 0.45 * strength,
    child: SizedBox.square(
      dimension: 100,
      child: Stack(
        clipBehavior: Clip.none,
        children: [
          Positioned.fill(
            child: DecoratedBox(
              decoration: BoxDecoration(
                color: look.color,
                shape: BoxShape.circle,
                boxShadow: const [BoxShadow(color: Colors.black45, blurRadius: 36, offset: Offset(0, 12))],
              ),
              child: Icon(look.icon, size: 48, color: Cm.mediaScrim),
            ),
          ),
          if (look.sign != null)
            Positioned(
              top: -4,
              right: -4,
              child: Container(
                width: 36,
                height: 36,
                alignment: Alignment.center,
                decoration: const BoxDecoration(color: Cm.mediaFg, shape: BoxShape.circle),
                child: Text(
                  look.sign!,
                  textScaler: TextScaler.noScaling,
                  style: CmType.label(Cm.mediaScrim, size: 26, weight: FontWeight.w600).copyWith(height: 1),
                ),
              ),
            ),
        ],
      ),
    ),
  );
}

/// The decision in words over the deck: outlined while leaning, solid once letting go will count.
class _IntentBadge extends StatelessWidget {
  const _IntentBadge({required this.look, required this.armed});
  final _DecisionLook look;
  final bool armed;

  @override
  Widget build(BuildContext context) {
    final ink = armed ? Cm.mediaScrim : Cm.mediaFg;
    return AnimatedScale(
      scale: armed ? 1.08 : 1,
      duration: Motion.of(context, Motion.instant),
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
        decoration: BoxDecoration(
          color: armed ? look.color : Cm.mediaScrim.withValues(alpha: 0.78),
          borderRadius: BorderRadius.circular(16),
          border: Border.all(color: look.color, width: 2),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(look.icon, size: 22, color: armed ? ink : look.color),
            const SizedBox(width: 8),
            Flexible(
              child: Text(look.label, style: CmType.label(ink, size: 17, weight: FontWeight.w700)),
            ),
          ],
        ),
      ),
    );
  }
}

/// One line under the card: how to start, what letting go would do, and what the last decision did.
class _StatusLine extends StatelessWidget {
  const _StatusLine({required this.drag, required this.result});
  final ValueNotifier<Offset> drag;
  final ValueNotifier<SwipeRecord?> result;

  @override
  Widget build(BuildContext context) {
    // At accessibility sizes the card needs the room; the badge on it still names the decision.
    if (isAccessibilityText(context)) return const SizedBox.shrink();
    final c = context.cm;
    final style = CmType.label(c.fgMuted, size: 13);
    // Screen readers get the same through the card's label and an announcement after each decision.
    return ExcludeSemantics(
      child: SizedBox(
        key: const ValueKey('swipe-status'),
        height: MediaQuery.textScalerOf(context).scale(20),
        child: ListenableBuilder(
          listenable: Listenable.merge([drag, result]),
          builder: (context, _) {
            final (lean, strength) = _lean(drag.value);
            final last = result.value;
            if (lean != null && strength > 0.15) {
              return Center(
                child: Text(
                  _look(lean).outcome,
                  style: style.copyWith(color: c.fg),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              );
            }
            if (last == null) {
              return Center(
                child: Text('Kartı bir yöne kaydır ya da aşağıdan seç', style: style, maxLines: 1, overflow: TextOverflow.ellipsis),
              );
            }
            final look = _look(last.decision);
            return Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Icon(look.icon, size: 15, color: look.color),
                const SizedBox(width: 6),
                Flexible(
                  child: Text(
                    last.item.media.title,
                    style: style.copyWith(color: c.fg),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
                const SizedBox(width: 5),
                Text(look.done, style: style),
              ],
            );
          },
        ),
      ),
    );
  }
}

/// The three directions, laid out where they are (left, up, right): a legend that lights up with the drag and also
/// decides by tap.
class _Directions extends StatelessWidget {
  const _Directions({required this.drag, required this.onDecide});
  final ValueNotifier<Offset> drag;
  final void Function(SwipeDecision) onDecide;

  @override
  Widget build(BuildContext context) => ValueListenableBuilder(
    valueListenable: drag,
    builder: (context, offset, _) {
      final (lean, strength) = _lean(offset);
      return Row(
        children: [
          for (final (i, d) in const [SwipeDecision.disliked, SwipeDecision.watched, SwipeDecision.liked].indexed) ...[
            if (i > 0) const SizedBox(width: 8),
            Expanded(
              child: _Direction(look: _look(d), active: lean == d ? strength : 0, onTap: () => onDecide(d)),
            ),
          ],
        ],
      );
    },
  );
}

class _Direction extends StatelessWidget {
  const _Direction({required this.look, required this.active, required this.onTap});
  final _DecisionLook look;

  /// 0–1: how close the current drag is to this decision.
  final double active;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final arrow = Icon(look.arrow, size: 14, color: c.fgMuted);
    final pointsRight = look.arrow == AppIcons.towardRight;
    return Pressable(
      onTap: onTap,
      semanticLabel: look.label,
      excludeChildSemantics: true,
      borderRadius: BorderRadius.circular(16),
      child: Transform.scale(
        scale: Motion.reduced(context) ? 1 : 1 + 0.08 * active,
        child: Container(
          constraints: const BoxConstraints(minHeight: 52),
          padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 7),
          decoration: BoxDecoration(
            color: look.color.withValues(alpha: 0.08 + 0.24 * active),
            borderRadius: BorderRadius.circular(16),
            border: Border.all(color: look.color.withValues(alpha: 0.3 + 0.7 * active)),
          ),
          child: Column(
            mainAxisAlignment: MainAxisAlignment.center,
            mainAxisSize: MainAxisSize.min,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  // The arrow points outward on its own side.
                  if (!pointsRight) ...[arrow, const SizedBox(width: 6)],
                  Icon(look.icon, size: 17, color: look.color),
                  if (pointsRight) ...[const SizedBox(width: 6), arrow],
                ],
              ),
              // Accessibility sizes: the icons stay (named for screen readers); the words are in the "…" menu.
              if (!isAccessibilityText(context)) ...[
                const SizedBox(height: 3),
                Text(look.label, style: CmType.label(c.fg, size: 12.5), textAlign: TextAlign.center, maxLines: 2),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

class _MatchPanel extends StatelessWidget {
  const _MatchPanel({required this.match, required this.compact});
  final Match match;
  final bool compact;

  @override
  Widget build(BuildContext context) => Container(
    padding: EdgeInsets.all(compact ? 10 : 13),
    decoration: BoxDecoration(
      color: Cm.mediaScrim.withValues(alpha: 0.55),
      borderRadius: BorderRadius.circular(14),
      border: Border.all(color: Cm.mediaLine.withValues(alpha: 0.18)),
    ),
    child: Row(
      children: [
        Container(
          width: 36,
          height: 36,
          decoration: BoxDecoration(
            shape: BoxShape.circle,
            color: Cm.matchBg,
            border: Border.all(color: Cm.match.withValues(alpha: 0.4)),
          ),
          child: Icon(AppIcons.match, size: 18, color: Cm.match),
        ),
        const SizedBox(width: 12),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text('%${match.percent} sana uygun', style: CmType.label(Cm.mediaFg, size: 16, weight: FontWeight.w600)),
              const SizedBox(height: 2),
              if (match.reason != null)
                Text(
                  reasonText(match.reason!, match.confidence),
                  style: CmType.body(Cm.mediaMuted, size: 13, height: 1.35),
                  maxLines: compact ? 1 : 2,
                  overflow: TextOverflow.ellipsis,
                ),
            ],
          ),
        ),
      ],
    ),
  );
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
                        (SwipeDecision.liked, 'beğendin'),
                        (SwipeDecision.watched, 'izlemişsin'),
                        (SwipeDecision.disliked, 'beğenmedin'),
                      ])
                        _Stat(icon: _look(d).icon, color: _look(d).color, value: deck.count(d), label: label),
                    ],
                  ),
                  if (likes.isNotEmpty) ...[
                    const SizedBox(height: 20),
                    Text('Sevdiklerin', style: CmType.label(c.fgMuted, size: 13)),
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
                    label: 'Beğendiklerime git',
                    variant: ButtonVariant.outline,
                    expand: true,
                    onPressed: () => context.go('/library?view=liked'),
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
  const _Stat({required this.icon, required this.color, required this.value, required this.label});
  final IconData icon;
  final Color color;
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
                Icon(icon, size: 15, color: color),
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
                child: Icon(look.icon, size: 12, color: Colors.white),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
