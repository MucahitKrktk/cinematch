import 'dart:math' as math;

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';

import '../core/theme/app_icons.dart';
import '../core/theme/tokens.dart';
import '../core/theme/typography.dart';
import '../core/widgets/glass.dart';

class _Tab {
  const _Tab(this.label, this.icon, this.spoken);
  final String label;
  final IconData Function({bool selected}) icon;

  /// What VoiceOver / TalkBack reads (may be more explicit than the short label).
  final String spoken;
}

const _tabs = <_Tab>[
  _Tab('Ana Sayfa', AppIcons.home, 'Ana Sayfa'),
  _Tab('Keşfet', AppIcons.discover, 'Keşfet'),
  _Tab('Kaydır', AppIcons.swipe, 'Film kaydır'),
  _Tab('Kütüphane', AppIcons.library, 'Kütüphane'),
  _Tab('Profil', AppIcons.profile, 'Profil'),
];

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
class AppShell extends StatelessWidget {
  const AppShell({super.key, required this.shell});
  final StatefulNavigationShell shell;

  @override
  Widget build(BuildContext context) {
    final keyboard = MediaQuery.viewInsetsOf(context).bottom > 0;
    return Scaffold(
      extendBody: true,
      body: shell,
      bottomNavigationBar: keyboard
          ? null
          : FloatingTabBar(
              index: shell.currentIndex,
              onSelect: (i) {
                if (i != shell.currentIndex) return shell.goBranch(i);
                // The current tab again: back to its first screen; already there, back to the top.
                final path = GoRouter.of(context).routerDelegate.currentConfiguration.uri.path;
                if (path == _roots[i]) {
                  tabReselect[i].value++;
                } else {
                  shell.goBranch(i, initialLocation: true);
                }
              },
            ),
    );
  }
}

/// Floating glass tab bar in the spirit of iOS's Liquid Glass tab bar. It is drawn by Flutter ([GlassSurface]); it is
/// not the native material. A capsule floats over the content, a soft selection capsule glides to the chosen tab,
/// icons go from outline to filled, pressing gives a short squeeze, and a finger can slide along the bar to pick a tab.
/// Opaque under Reduce Transparency / Increase Contrast, instant under Reduce Motion; labels stay compact and, at
/// accessibility text sizes, a long press shows the large content viewer (HIG, tab bars).
class FloatingTabBar extends StatefulWidget {
  const FloatingTabBar({super.key, required this.index, required this.onSelect});
  final int index;
  final ValueChanged<int> onSelect;

  static const height = 62.0;
  static const inset = 4.0;

  @override
  State<FloatingTabBar> createState() => _FloatingTabBarState();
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

  void _select(int i) {
    if (i != widget.index) HapticFeedback.selectionClick();
    widget.onSelect(i);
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
                  Icon(tab.icon(selected: i == widget.index), size: 54, color: c.fg),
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
    final c = context.cm;
    final safeBottom = MediaQuery.paddingOf(context).bottom;
    final shown = _dragIndex ?? widget.index;
    final slide = Motion.of(context, const Duration(milliseconds: 340));

    return Semantics(
      container: true,
      explicitChildNodes: true,
      label: 'Sekmeler',
      child: Padding(
        padding: EdgeInsets.fromLTRB(16, 0, 16, math.max(safeBottom - 8, 12)),
        child: GlassSurface(
          borderRadius: BorderRadius.circular(FloatingTabBar.height / 2),
          shadow: true,
          child: SizedBox(
            height: FloatingTabBar.height,
            child: LayoutBuilder(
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
                    if (i != null) widget.onSelect(i);
                  },
                  onHorizontalDragCancel: () => setState(() => _dragIndex = null),
                  child: Stack(
                    children: [
                      AnimatedPositioned(
                        duration: slide,
                        curve: Motion.emphasized,
                        left: FloatingTabBar.inset + shown * tabWidth,
                        top: FloatingTabBar.inset,
                        bottom: FloatingTabBar.inset,
                        width: tabWidth,
                        child: AnimatedScale(
                          scale: _dragIndex != null || _pressed == shown ? 1.05 : 1,
                          duration: Motion.of(context, Motion.fast),
                          curve: Motion.standard,
                          child: const _SelectionCapsule(radius: (FloatingTabBar.height - FloatingTabBar.inset * 2) / 2),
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
                                  colors: c,
                                  onPressed: (down) => setState(() => _pressed = down ? i : null),
                                  onTap: () => _select(i),
                                  onLongPressStart: _largeText ? () => _showMagnifier(i) : null,
                                  onLongPressEnd: _largeText
                                      ? () {
                                          _hideMagnifier();
                                          _select(i);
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
            ),
          ),
        ),
      ),
    );
  }
}

class _SelectionCapsule extends StatelessWidget {
  const _SelectionCapsule({required this.radius});
  final double radius;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final highContrast = MediaQuery.highContrastOf(context);
    return DecoratedBox(
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(radius),
        color: solidMaterials(context) ? c.surfaceRaised : (c.isDark ? Colors.white.withValues(alpha: 0.12) : const Color(0x141C1610)),
        border: Border.all(
          color: highContrast
              ? c.fg.withValues(alpha: 0.6)
              : (c.isDark ? Colors.white.withValues(alpha: 0.1) : Colors.white.withValues(alpha: 0.9)),
        ),
      ),
    );
  }
}

class _TabItem extends StatelessWidget {
  const _TabItem({
    required this.tab,
    required this.index,
    required this.selected,
    required this.pressed,
    required this.colors,
    required this.onPressed,
    required this.onTap,
    required this.onLongPressStart,
    required this.onLongPressEnd,
  });

  final _Tab tab;
  final int index;
  final bool selected;
  final bool pressed;
  final CmColors colors;
  final ValueChanged<bool> onPressed;
  final VoidCallback onTap;
  final VoidCallback? onLongPressStart;
  final VoidCallback? onLongPressEnd;

  @override
  Widget build(BuildContext context) {
    // Unselected items are stronger than `fgMuted`: the bar floats over changing artwork.
    final fg = selected ? colors.fg : colors.fg.withValues(alpha: colors.isDark ? 0.74 : 0.72);
    final fast = Motion.of(context, Motion.fast);
    return Semantics(
      button: true,
      selected: selected,
      label: '${tab.spoken}, sekme ${index + 1} / ${_tabs.length}',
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
                  size: 22,
                  color: fg,
                ),
              ),
              const SizedBox(height: 3),
              // Labels stay compact (the large content viewer covers big text sizes); shrunk if needed, never cut.
              MediaQuery.withClampedTextScaling(
                maxScaleFactor: 1.15,
                child: FittedBox(
                  fit: BoxFit.scaleDown,
                  child: AnimatedDefaultTextStyle(
                    duration: fast,
                    style: CmType.label(fg, size: 10.5, weight: selected ? FontWeight.w600 : FontWeight.w500),
                    child: Text(tab.label, maxLines: 1, softWrap: false),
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
