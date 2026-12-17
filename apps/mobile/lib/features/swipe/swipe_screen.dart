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

/// The decision a drag points at (right: liked, left: disliked, mostly upward: watchlist) and how close (0–1) it is
/// to committing.
(SwipeDecision?, double) _lean(Offset o) {
  if (o.dy < 0 && -o.dy > o.dx.abs()) return (SwipeDecision.watchlistAdded, (-o.dy / _commitDistance).clamp(0.0, 1.0));
  if (o.dx == 0) return (null, 0);
  return (o.dx > 0 ? SwipeDecision.liked : SwipeDecision.disliked, (o.dx.abs() / _commitDistance).clamp(0.0, 1.0));
}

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
      SwipeDecision.watchlistAdded => Offset(_drag.value.dx, -MediaQuery.sizeOf(context).height),
    };
    await _animateTo(target, const Duration(milliseconds: 280), Motion.exit);
    if (!mounted) return;
    final title = _deck.top!.media.title;
    _drag.value = Offset.zero;
    _busy = false;
    try {
      await _deck.decide(decision);
      SemanticsService.sendAnnouncement(view, switch (decision) {
        SwipeDecision.liked => '$title: ilgini çekti olarak kaydedildi',
        SwipeDecision.disliked => '$title: ilgini çekmedi olarak kaydedildi',
        SwipeDecision.watchlistAdded => '$title izleme listene eklendi',
      }, TextDirection.ltr);
    } catch (e) {
      if (mounted) showError(context, e);
    }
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
          if (top != null) ...[
            _MenuRow(
              icon: AppIcons.favoriteOn,
              color: Cm.like,
              label: 'İlgimi çekti',
              hint: 'Sağa kaydır',
              onTap: () => _commit(SwipeDecision.liked),
            ),
            _MenuRow(
              icon: AppIcons.remove,
              color: Cm.dislike,
              label: 'İlgimi çekmedi',
              hint: 'Sola kaydır',
              onTap: () => _commit(SwipeDecision.disliked),
            ),
            _MenuRow(
              icon: AppIcons.add,
              color: Cm.watchlist,
              label: 'İzleme listesine ekle',
              hint: 'Yukarı kaydır',
              onTap: () => _commit(SwipeDecision.watchlistAdded),
            ),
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
                  // Gestures decide; the "…" menu and the card's accessibility actions are the alternatives.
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
        final compact = box.maxHeight < 470;
        final cards = _deck.deck.take(3).toList();
        return ValueListenableBuilder(
          valueListenable: _drag,
          builder: (context, offset, _) {
            final progress = _lean(offset).$2;
            return Stack(
              clipBehavior: Clip.none,
              children: [
                for (var i = cards.length - 1; i >= 1; i--) _waiting(cards[i], i, progress, compact),
                _topCard(context, cards.first, offset, box, compact),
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
        onPanUpdate: _busy ? null : (d) => _drag.value += d.delta,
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
                const CustomSemanticsAction(label: 'İlgimi çekti'): () => _commit(SwipeDecision.liked),
                const CustomSemanticsAction(label: 'İlgimi çekmedi'): () => _commit(SwipeDecision.disliked),
                const CustomSemanticsAction(label: 'İzleme listesine ekle'): () => _commit(SwipeDecision.watchlistAdded),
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
          'Sağa kaydır: ilgimi çekti, sola: ilgimi çekmedi, yukarı: izleme listesine ekle.',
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
            // Drag feedback: an edge tint and a small icon, never stamps.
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
                    Expanded(child: Wrap(spacing: 6, runSpacing: 6, children: [for (final g in m.genres.take(2)) GlassChip(g)])),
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
                      style: CmType.display(compact ? 30 : 36, color: Cm.mediaFg, weight: FontWeight.w600),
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
              style: CmType.display(30, color: Cm.mediaFg, weight: FontWeight.w600),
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
    final (color, icon, edge, badge) = switch (lean) {
      SwipeDecision.liked => (Cm.like, AppIcons.favoriteOn, Alignment.centerRight, const Alignment(0.82, -0.62)),
      SwipeDecision.disliked => (Cm.dislike, AppIcons.remove, Alignment.centerLeft, const Alignment(-0.82, -0.62)),
      SwipeDecision.watchlistAdded => (Cm.watchlist, AppIcons.add, Alignment.topCenter, const Alignment(0, -0.5)),
    };
    return IgnorePointer(
      child: Stack(
        fit: StackFit.expand,
        children: [
          DecoratedBox(
            decoration: BoxDecoration(
              gradient: LinearGradient(
                begin: edge,
                end: -edge,
                colors: [
                  color.withValues(alpha: 0.45 * strength),
                  color.withValues(alpha: 0),
                ],
                stops: const [0, 0.55],
              ),
            ),
          ),
          Align(
            alignment: badge,
            child: Opacity(
              opacity: strength,
              child: Container(
                width: 52,
                height: 52,
                decoration: BoxDecoration(shape: BoxShape.circle, color: color.withValues(alpha: 0.9)),
                child: Icon(icon, color: Colors.white, size: 26),
              ),
            ),
          ),
        ],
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

class _SessionSummary extends StatelessWidget {
  const _SessionSummary({required this.deck, required this.finished});
  final SwipeController deck;
  final bool finished;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final (title, body) = progressCopy(deck.confidence);
    final recent = deck.history.reversed.take(6).toList();
    return SingleChildScrollView(
      child: Container(
        padding: const EdgeInsets.all(22),
        decoration: BoxDecoration(
          color: c.surface.withValues(alpha: 0.85),
          borderRadius: BorderRadius.circular(Radii.poster),
          border: Border.all(color: c.line),
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Eyebrow(finished ? 'Bu turluk bu kadar' : 'Oturum özeti'),
            const SizedBox(height: 10),
            // Inside the summary card: gutter 20 + card padding 22 on each side.
            EditorialHeader(inset: 84, title: '${deck.history.length} yapım', accent: 'değerlendirdin.', size: 34),
            const SizedBox(height: 18),
            Row(
              children: [
                _Stat(icon: AppIcons.favoriteOn, color: Cm.like, value: deck.count(SwipeDecision.liked), label: 'ilgini çekti'),
                _Stat(icon: AppIcons.add, color: Cm.watchlist, value: deck.count(SwipeDecision.watchlistAdded), label: 'listene eklendi'),
                _Stat(icon: AppIcons.remove, color: Cm.dislike, value: deck.count(SwipeDecision.disliked), label: 'ilgini çekmedi'),
              ],
            ),
            if (recent.isNotEmpty) ...[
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
            const SizedBox(height: 20),
            Text(title, style: CmType.label(c.fg, size: 15, weight: FontWeight.w600)),
            const SizedBox(height: 4),
            Text(body, style: CmType.body(c.fgMuted, size: 14)),
            const SizedBox(height: 22),
            if (!finished)
              CmButton(label: 'Devam et', icon: AppIcons.forward, expand: true, onPressed: deck.continueAfterSummary)
            else
              CmButton(label: 'Keşfet’te devam et', icon: AppIcons.discover(), expand: true, onPressed: () => context.go('/discover')),
            const SizedBox(height: 10),
            CmButton(
              label: 'İzleme listeme git',
              variant: ButtonVariant.outline,
              expand: true,
              onPressed: () => context.go('/library?view=watchlist'),
            ),
          ],
        ),
      ),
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
                Text(
                  '$value',
                  style: CmType.display(28, color: c.fg, weight: FontWeight.w600),
                ),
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
    final (icon, color, label) = switch (record.decision) {
      SwipeDecision.liked => (AppIcons.favoriteOn, Cm.like, 'ilgini çekti'),
      SwipeDecision.disliked => (AppIcons.remove, Cm.dislike, 'ilgini çekmedi'),
      SwipeDecision.watchlistAdded => (AppIcons.add, Cm.watchlist, 'listene eklendi'),
    };
    return Pressable(
      onTap: () => openMedia(context, record.item.media.id),
      semanticLabel: '${record.item.media.title}: $label',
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
                decoration: BoxDecoration(shape: BoxShape.circle, color: color),
                child: Icon(icon, size: 12, color: Colors.white),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
