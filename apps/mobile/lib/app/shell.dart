import 'dart:math' as math;
import 'dart:ui' as ui;

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';

import '../core/theme/app_icons.dart';
import '../core/theme/tokens.dart';
import '../core/theme/typography.dart';
import '../core/widgets/glass.dart';
import '../core/widgets/pressable.dart';
import '../core/widgets/states.dart';
import '../data/models.dart';
import 'app_state.dart';

class _Tab {
  const _Tab(this.branch, this.label, this.icon, this.spoken);

  /// Its branch in the router (see [_roots]).
  final int branch;
  final String label;
  final IconData Function({bool selected}) icon;

  /// What VoiceOver / TalkBack reads (may be more explicit than the short label).
  final String spoken;
}

/// Four places in the capsule; the fifth, Keşfet, is the separate search button beside it.
const _tabs = <_Tab>[
  _Tab(0, 'Ana Sayfa', AppIcons.home, 'Ana Sayfa'),
  _Tab(2, 'Kaydır', AppIcons.swipe, 'Film kaydır'),
  _Tab(3, 'Filmlerim', AppIcons.library, 'Filmlerim'),
  _Tab(4, 'Profil', AppIcons.profile, 'Profil'),
];
const _discover = 1;

/// First screen of each tab, in tab order.
const _roots = ['/home', '/discover', '/swipe', '/library', '/profile'];

/// Ticks when the current tab is tapped again while it already shows its first screen; that screen's scroll view
/// listens and returns to the top (HIG, tab bars). Switching tabs never ticks it, so positions are kept.
final tabReselect = List.generate(_roots.length, (_) => ValueNotifier(0));

/// The first screen of tab [index]: when that tab is tapped again on this screen, its main scroll view (the route's
/// primary scroll controller) goes back to the top — smoothly, or at once under Reduce Motion.
class TabRoot extends StatefulWidget {
  const TabRoot({super.key, required this.index, required this.child});
  final int index;
  final Widget child;

  @override
  State<TabRoot> createState() => _TabRootState();
}

class _TabRootState extends State<TabRoot> {
  @override
  void initState() {
    super.initState();
    tabReselect[widget.index].addListener(_toTop);
  }

  @override
  void dispose() {
    tabReselect[widget.index].removeListener(_toTop);
    super.dispose();
  }

  void _toTop() {
    final controller = PrimaryScrollController.maybeOf(context);
    if (controller == null || !controller.hasClients) return;
    for (final position in controller.positions.toList()) {
      if (position.pixels <= position.minScrollExtent) continue;
      if (Motion.reduced(context)) {
        position.jumpTo(position.minScrollExtent);
      } else {
        position.animateTo(position.minScrollExtent, duration: Motion.slow, curve: Motion.standard);
      }
    }
  }

  @override
  Widget build(BuildContext context) => widget.child;
}

/// Tabs keep their own back stacks (StatefulShellRoute). The floating bar is the Scaffold's bottomNavigationBar with
/// `extendBody`, so the body's MediaQuery bottom padding already includes the bar: content and snack bars stay above it.
class AppShell extends StatefulWidget {
  const AppShell({super.key, required this.shell});
  final StatefulNavigationShell shell;

  @override
  State<AppShell> createState() => _AppShellState();
}

class _AppShellState extends State<AppShell> {
  /// The capsule tab to go back to from Keşfet.
  int _lastTab = 0;

  static final _title = RegExp(r'/m/([^/?]+)$');

  void _select(int i) {
    final shell = widget.shell;
    if (i != shell.currentIndex) return shell.goBranch(i);
    // The current tab again: back to its first screen; already there, back to the top.
    if (_location(context) == _roots[i]) {
      tabReselect[i].value++;
    } else {
      shell.goBranch(i, initialLocation: true);
    }
  }

  /// The screen on top, pushed ones included.
  static String _location(BuildContext context) {
    final config = GoRouter.of(context).routerDelegate.currentConfiguration;
    return config.isEmpty ? '' : config.last.matchedLocation;
  }

  @override
  Widget build(BuildContext context) {
    final keyboard = MediaQuery.viewInsetsOf(context).bottom > 0;
    final index = widget.shell.currentIndex;
    if (index != _discover) _lastTab = index;
    return Scaffold(
      extendBody: true,
      body: widget.shell,
      bottomNavigationBar: keyboard
          ? null
          : ListenableBuilder(
              listenable: GoRouter.of(context).routerDelegate,
              builder: (context, _) {
                final location = _location(context);
                final title = _title.firstMatch(location)?.group(1);
                return FloatingTabBar(
                  index: index,
                  home: _lastTab,
                  mode: title != null
                      ? TabBarMode.title
                      : location == _roots[_discover]
                      ? TabBarMode.search
                      : TabBarMode.tabs,
                  // These screens are pictures from edge to edge whatever the theme.
                  overArtwork: location == _roots[0] || location == _roots[1] || location == _roots[2],
                  action: title == null ? null : TitleAction(id: title),
                  onSelect: _select,
                  onSearch: () => context.push('/discover/search'),
                );
              },
            ),
    );
  }
}

/// What the middle of the bar offers on a title's page, following where the title stands: put it on the list, take it
/// off, or — once it has been watched — say whether it was loved.
class TitleAction extends StatelessWidget {
  const TitleAction({super.key, required this.id});
  final String id;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final s = app.stateOf(id);
    final loved = s.reaction == Reaction.like;
    final (icon, label, action) = s.isWatched
        ? (
            loved ? AppIcons.likeOn : AppIcons.like,
            loved ? 'Sevdin' : 'Sevdin mi?',
            loved ? InteractionAction.clearReaction : InteractionAction.like,
          )
        : s.inWatchlist
        ? (AppIcons.check, 'Listende', InteractionAction.watchlistRemove)
        : (AppIcons.add, 'Listeme ekle', InteractionAction.watchlistAdd);
    return Pressable(
      onTap: () async {
        HapticFeedback.lightImpact();
        try {
          await app.interact(id, action, source: InteractionSource.detail);
        } catch (e) {
          if (context.mounted) showError(context, e);
        }
      },
      semanticLabel: switch (action) {
        InteractionAction.watchlistRemove => 'Listende. Çıkarmak için dokun.',
        InteractionAction.clearReaction => 'Sevdin. Kaldırmak için dokun.',
        _ => label,
      },
      excludeChildSemantics: true,
      borderRadius: BorderRadius.circular(Radii.pill),
      child: Center(
        child: FittedBox(
          fit: BoxFit.scaleDown,
          child: MediaQuery.withClampedTextScaling(
            maxScaleFactor: 1.3,
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                Icon(icon, size: 21, color: _barInk(context)),
                const SizedBox(width: 8),
                Text(label, style: CmType.label(_barInk(context), size: 16.5, weight: FontWeight.w600)),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// Labels on the bar: white on dark glass, black on light glass.
Color _barInk(BuildContext context) => _BarInk.of(context) ? Cm.white : context.cm.fg;

class _BarInk extends InheritedWidget {
  const _BarInk({required this.overArtwork, required super.child});
  final bool overArtwork;

  static bool of(BuildContext context) => context.dependOnInheritedWidgetOfExactType<_BarInk>()?.overArtwork ?? false;

  @override
  bool updateShouldNotify(_BarInk old) => old.overArtwork != overArtwork;
}

/// How the bar is laid out: four tabs and the search button; on a title's page the tabs fold into one button and the
/// title's own action takes the middle; in Keşfet the search button opens into a field.
enum TabBarMode { tabs, title, search }

/// Floating glass bar in the spirit of iOS's Liquid Glass tab bar, drawn by Flutter ([GlassSurface]). The selected tab
/// sits in a second, clearer piece of glass that glides along; a finger can slide along the capsule to pick a tab.
/// Opaque under Reduce Transparency / Increase Contrast, instant under Reduce Motion; labels stay compact and, at
/// accessibility text sizes, a long press shows the large content viewer (HIG, tab bars).
class FloatingTabBar extends StatefulWidget {
  const FloatingTabBar({
    super.key,
    required this.index,
    required this.home,
    required this.mode,
    required this.overArtwork,
    required this.onSelect,
    required this.onSearch,
    this.action,
  });

  /// The current branch, and the capsule tab the folded button stands for.
  final int index;
  final int home;
  final TabBarMode mode;
  final bool overArtwork;
  final Widget? action;
  final ValueChanged<int> onSelect;
  final VoidCallback onSearch;

  static const height = 62.0;
  static const compact = 52.0;
  static const inset = 4.0;
  static const gap = 10.0;

  @override
  State<FloatingTabBar> createState() => _FloatingTabBarState();
}

/// Widths of the left and right pieces and their height; what is left between them is the middle piece.
class _Shape {
  const _Shape(this.left, this.right, this.height);
  final double left;
  final double right;
  final double height;

  static _Shape lerp(_Shape a, _Shape b, double t) =>
      _Shape(ui.lerpDouble(a.left, b.left, t)!, ui.lerpDouble(a.right, b.right, t)!, ui.lerpDouble(a.height, b.height, t)!);

  @override
  bool operator ==(Object other) => other is _Shape && other.left == left && other.right == right && other.height == height;

  @override
  int get hashCode => Object.hash(left, right, height);
}

class _ShapeTween extends Tween<_Shape> {
  _ShapeTween({super.end});

  @override
  _Shape lerp(double t) => _Shape.lerp(begin!, end!, t);
}

class _FloatingTabBarState extends State<FloatingTabBar> {
  /// The tab under the finger while sliding along the bar.
  int? _dragIndex;
  int? _pressed;
  OverlayEntry? _magnifier;

  @override
  void dispose() {
    _hideMagnifier();
    super.dispose();
  }

  int _indexAt(double dx, double width) =>
      ((dx - FloatingTabBar.inset) / ((width - FloatingTabBar.inset * 2) / _tabs.length)).floor().clamp(0, _tabs.length - 1);

  void _select(int branch) {
    if (branch != widget.index) HapticFeedback.selectionClick();
    widget.onSelect(branch);
  }

  bool get _largeText => MediaQuery.textScalerOf(context).scale(10) >= 13.5;

  void _showMagnifier(int i) {
    _hideMagnifier();
    final tab = _tabs[i];
    _magnifier = OverlayEntry(
      builder: (context) {
        final c = context.cm;
        return IgnorePointer(
          child: Center(
            child: Container(
              width: 168,
              padding: const EdgeInsets.symmetric(vertical: 22, horizontal: 16),
              decoration: BoxDecoration(
                color: c.surfaceRaised,
                borderRadius: BorderRadius.circular(22),
                border: Border.all(color: c.lineStrong),
              ),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Icon(tab.icon(selected: tab.branch == widget.index), size: 54, color: c.fg),
                  const SizedBox(height: 10),
                  Text(
                    tab.label,
                    style: CmType.label(c.fg, size: 22, weight: FontWeight.w600),
                    textAlign: TextAlign.center,
                    textScaler: TextScaler.noScaling,
                  ),
                ],
              ),
            ),
          ),
        );
      },
    );
    Overlay.of(context).insert(_magnifier!);
  }

  void _hideMagnifier() {
    _magnifier?.remove();
    _magnifier = null;
  }

  @override
  Widget build(BuildContext context) {
    final safeBottom = MediaQuery.paddingOf(context).bottom;
    const small = FloatingTabBar.compact, big = FloatingTabBar.height, gap = FloatingTabBar.gap;
    return Semantics(
      container: true,
      explicitChildNodes: true,
      label: 'Sekmeler',
      child: _BarInk(
        overArtwork: widget.overArtwork || context.cm.isDark,
        child: Padding(
          padding: EdgeInsets.fromLTRB(20, 0, 20, math.max(safeBottom - 13, 12)),
          child: SizedBox(
            // The bar keeps its room when it folds, so the page under it does not move.
            height: big,
            child: LayoutBuilder(
              builder: (context, box) {
                final w = math.min(box.maxWidth, 460.0);
                final target = switch (widget.mode) {
                  TabBarMode.tabs => _Shape(w - big - gap, big, big),
                  TabBarMode.title => const _Shape(small, small, small),
                  TabBarMode.search => _Shape(small, w - small - gap, small),
                };
                return Align(
                  alignment: Alignment.bottomCenter,
                  child: SizedBox(
                    width: w,
                    child: TweenAnimationBuilder<_Shape>(
                      tween: _ShapeTween(end: target),
                      duration: Motion.of(context, Motion.slow),
                      curve: Motion.emphasized,
                      builder: (context, shape, _) => _pieces(context, shape, w),
                    ),
                  ),
                );
              },
            ),
          ),
        ),
      ),
    );
  }

  Widget _pieces(BuildContext context, _Shape shape, double w) {
    const gap = FloatingTabBar.gap;
    final middle = w - shape.left - shape.right - gap * 2;
    // 0 when folded, 1 when the tabs have their full width.
    final open = ((shape.left - FloatingTabBar.compact) / math.max(1, w - FloatingTabBar.height - gap - FloatingTabBar.compact)).clamp(
      0.0,
      1.0,
    );
    final field = ((shape.right - FloatingTabBar.height) / 120).clamp(0.0, 1.0);
    Widget piece(double width, Widget child) => SizedBox(
      width: width,
      height: shape.height,
      child: GlassSurface(
        borderRadius: BorderRadius.circular(shape.height / 2),
        overArtwork: widget.overArtwork,
        shadow: true,
        refract: true,
        child: child,
      ),
    );
    return Align(
      alignment: Alignment.bottomCenter,
      heightFactor: 1,
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.end,
        children: [
          piece(shape.left, widget.mode == TabBarMode.tabs ? _faded(open, _tabRow(context)) : _faded(1 - open, _folded(context))),
          const SizedBox(width: gap),
          if (middle > FloatingTabBar.compact && widget.action != null) ...[
            piece(middle, _faded((middle / (w * 0.5)).clamp(0.0, 1.0), widget.action!)),
            const SizedBox(width: gap),
          ] else
            const Spacer(),
          piece(shape.right, _search(context, field, shape.right)),
        ],
      ),
    );
  }

  /// Fades what is on the glass, never the glass itself (a faded backdrop filter loses its backdrop).
  Widget _faded(double t, Widget child) => t >= 1 ? child : Opacity(opacity: t, child: child);

  /// The capsule folded into one button: the tab you came from.
  Widget _folded(BuildContext context) {
    final i = _tabs.indexWhere((t) => t.branch == widget.home);
    final tab = _tabs[i];
    return Semantics(
      button: true,
      selected: widget.index == tab.branch,
      label: '${tab.spoken}, sekme ${i + 1} / ${_roots.length}',
      excludeSemantics: true,
      onTap: () => _select(tab.branch),
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: () => _select(tab.branch),
        child: Center(
          child: Icon(tab.icon(selected: widget.index == tab.branch), size: 24, color: _barInk(context)),
        ),
      ),
    );
  }

  Widget _search(BuildContext context, double field, double width) {
    final searching = widget.mode == TabBarMode.search;
    final selected = widget.index == _discover;
    final ink = _barInk(context);
    void tap() => searching ? widget.onSearch() : _select(_discover);
    return Semantics(
      button: true,
      selected: selected,
      label: searching ? 'Ara: film, dizi ya da oyuncu' : 'Keşfet, sekme ${_roots.length} / ${_roots.length}',
      excludeSemantics: true,
      onTap: tap,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: tap,
        child: ClipRect(
          // The icon glides from the middle of the circle to the start of the field.
          child: Row(
            children: [
              SizedBox(width: ui.lerpDouble((width - 25) / 2, 18, field)),
              Icon(AppIcons.search, size: ui.lerpDouble(25, 22, field), color: ink),
              if (field > 0.3) ...[
                const SizedBox(width: 10),
                Expanded(
                  child: Opacity(
                    opacity: field,
                    child: MediaQuery.withClampedTextScaling(
                      maxScaleFactor: 1.3,
                      child: Text(
                        'Film, dizi ya da oyuncu',
                        style: CmType.label(ink, size: 16.5),
                        maxLines: 1,
                        softWrap: false,
                        overflow: TextOverflow.ellipsis,
                      ),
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

  Widget _tabRow(BuildContext context) {
    final selected = _tabs.indexWhere((t) => t.branch == widget.index);
    final shown = _dragIndex ?? selected;
    return LayoutBuilder(
      builder: (context, box) {
        final tabWidth = (box.maxWidth - FloatingTabBar.inset * 2) / _tabs.length;
        return GestureDetector(
          behavior: HitTestBehavior.opaque,
          onHorizontalDragStart: (d) => setState(() => _dragIndex = _indexAt(d.localPosition.dx, box.maxWidth)),
          onHorizontalDragUpdate: (d) {
            final i = _indexAt(d.localPosition.dx, box.maxWidth);
            if (i != _dragIndex) {
              HapticFeedback.selectionClick();
              setState(() => _dragIndex = i);
            }
          },
          onHorizontalDragEnd: (_) {
            final i = _dragIndex;
            setState(() => _dragIndex = null);
            if (i != null) widget.onSelect(_tabs[i].branch);
          },
          onHorizontalDragCancel: () => setState(() => _dragIndex = null),
          child: Stack(
            children: [
              // In Keşfet no tab of the capsule is current.
              if (shown >= 0)
                AnimatedPositioned(
                  duration: Motion.of(context, const Duration(milliseconds: 340)),
                  curve: Motion.emphasized,
                  left: FloatingTabBar.inset + shown * tabWidth,
                  top: FloatingTabBar.inset,
                  bottom: FloatingTabBar.inset,
                  width: tabWidth,
                  child: AnimatedScale(
                    scale: _dragIndex != null || _pressed == shown ? 1.05 : 1,
                    duration: Motion.of(context, Motion.fast),
                    curve: Motion.standard,
                    child: const _SelectionGlass(),
                  ),
                ),
              Padding(
                padding: const EdgeInsets.symmetric(horizontal: FloatingTabBar.inset),
                child: Row(
                  children: [
                    for (var i = 0; i < _tabs.length; i++)
                      Expanded(
                        child: _TabItem(
                          tab: _tabs[i],
                          index: i,
                          selected: i == shown,
                          pressed: _pressed == i,
                          onPressed: (down) => setState(() => _pressed = down ? i : null),
                          onTap: () => _select(_tabs[i].branch),
                          onLongPressStart: _largeText ? () => _showMagnifier(i) : null,
                          onLongPressEnd: _largeText
                              ? () {
                                  _hideMagnifier();
                                  _select(_tabs[i].branch);
                                }
                              : null,
                        ),
                      ),
                  ],
                ),
              ),
            ],
          ),
        );
      },
    );
  }
}

/// The clearer piece of glass under the selected tab: only light, no colour of its own.
class _SelectionGlass extends StatelessWidget {
  const _SelectionGlass();

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final onDark = _BarInk.of(context);
    final radius = BorderRadius.circular((FloatingTabBar.height - FloatingTabBar.inset * 2) / 2);
    if (solidMaterials(context)) {
      return DecoratedBox(
        decoration: BoxDecoration(
          borderRadius: radius,
          color: onDark ? const Color(0xFF2A2B30) : c.surfaceRaised,
          border: Border.all(color: (onDark ? Cm.white : c.fg).withValues(alpha: 0.6)),
        ),
      );
    }
    return CustomPaint(
      painter: _SelectionPainter(dark: onDark),
      child: const SizedBox.expand(),
    );
  }
}

class _SelectionPainter extends CustomPainter {
  _SelectionPainter({required this.dark});
  final bool dark;

  @override
  void paint(Canvas canvas, Size size) {
    final rect = Offset.zero & size;
    final shape = RRect.fromRectAndRadius(rect, Radius.circular(size.height / 2));
    final tone = dark ? Colors.white : const Color(0xFF111113);
    LinearGradient sweep(List<double> a) => LinearGradient(
      begin: Alignment.topLeft,
      end: Alignment.bottomRight,
      colors: [for (final x in a) tone.withValues(alpha: x)],
      stops: const [0, 0.5, 1],
    );
    canvas
      ..drawRRect(shape, Paint()..shader = sweep(dark ? const [0.2, 0.09, 0.15] : const [0.05, 0.08, 0.06]).createShader(rect))
      ..drawRRect(
        shape.deflate(0.5),
        Paint()
          ..style = PaintingStyle.stroke
          ..strokeWidth = 1
          ..shader = sweep(dark ? const [0.6, 0.16, 0.36] : const [0.04, 0.1, 0.12]).createShader(rect),
      );
  }

  @override
  bool shouldRepaint(_SelectionPainter old) => old.dark != dark;
}

class _TabItem extends StatelessWidget {
  const _TabItem({
    required this.tab,
    required this.index,
    required this.selected,
    required this.pressed,
    required this.onPressed,
    required this.onTap,
    required this.onLongPressStart,
    required this.onLongPressEnd,
  });

  final _Tab tab;
  final int index;
  final bool selected;
  final bool pressed;
  final ValueChanged<bool> onPressed;
  final VoidCallback onTap;
  final VoidCallback? onLongPressStart;
  final VoidCallback? onLongPressEnd;

  @override
  Widget build(BuildContext context) {
    final ink = _barInk(context);
    // Soft halo so white stays readable where the picture behind is bright.
    final halo = _BarInk.of(context) ? const [Shadow(color: Color(0x66000000), blurRadius: 6)] : null;
    final fast = Motion.of(context, Motion.fast);
    return Semantics(
      button: true,
      selected: selected,
      label: '${tab.spoken}, sekme ${index + 1} / ${_roots.length}',
      excludeSemantics: true,
      onTap: onTap,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTapDown: (_) => onPressed(true),
        onTapUp: (_) => onPressed(false),
        onTapCancel: () => onPressed(false),
        onTap: onTap,
        onLongPressStart: onLongPressStart == null ? null : (_) => onLongPressStart!(),
        onLongPressEnd: onLongPressEnd == null ? null : (_) => onLongPressEnd!(),
        child: AnimatedScale(
          scale: pressed ? 0.9 : 1,
          duration: Motion.of(context, Motion.instant),
          curve: Motion.standard,
          child: Column(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AnimatedSwitcher(
                duration: fast,
                switchInCurve: Motion.emphasized,
                transitionBuilder: (child, a) => FadeTransition(
                  opacity: a,
                  child: ScaleTransition(scale: Tween(begin: 0.82, end: 1.0).animate(a), child: child),
                ),
                child: Icon(
                  tab.icon(selected: selected),
                  key: ValueKey(selected),
                  size: 24,
                  color: ink,
                  shadows: halo,
                ),
              ),
              const SizedBox(height: 2),
              // Labels stay compact (the large content viewer covers big text sizes); shrunk if needed, never cut.
              MediaQuery.withClampedTextScaling(
                maxScaleFactor: 1.15,
                child: FittedBox(
                  fit: BoxFit.scaleDown,
                  child: Text(
                    tab.label,
                    maxLines: 1,
                    softWrap: false,
                    style: CmType.label(ink, size: 10.5, weight: FontWeight.w600).copyWith(shadows: halo),
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
