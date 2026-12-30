import 'dart:math' as math;
import 'dart:ui';

import 'package:flutter/cupertino.dart' show CupertinoDialogAction;
import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../theme/tokens.dart';
import '../theme/typography.dart';
import 'buttons.dart';
import '../util/text_size.dart';
import 'pressable.dart';
import '../theme/app_icons.dart';
import 'glass.dart';

/// Bottom padding that keeps the last item clear of the floating tab bar and the home indicator.
double bottomClearance(BuildContext context, [double extra = 24]) => MediaQuery.paddingOf(context).bottom + extra;

/// Pushed page inside a tab: a slim bar (back + optional title) that turns into glass once content scrolls under it.
class CmPage extends StatefulWidget {
  const CmPage({super.key, this.title, required this.slivers, this.actions = const [], this.onRefresh, this.showBack = true});
  final String? title;
  final List<Widget> slivers;
  final List<Widget> actions;
  final Future<void> Function()? onRefresh;
  final bool showBack;

  @override
  State<CmPage> createState() => _CmPageState();
}

class _CmPageState extends State<CmPage> {
  bool _scrolled = false;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final top = MediaQuery.paddingOf(context).top;
    Widget scroll = NotificationListener<ScrollNotification>(
      onNotification: (n) {
        if (n.depth == 0) {
          final s = n.metrics.pixels > 8;
          if (s != _scrolled) setState(() => _scrolled = s);
        }
        return false;
      },
      child: CustomScrollView(
        slivers: [
          SliverToBoxAdapter(child: SizedBox(height: top + 60)),
          ...widget.slivers,
          SliverToBoxAdapter(child: SizedBox(height: bottomClearance(context))),
        ],
      ),
    );
    if (widget.onRefresh != null) {
      scroll = RefreshIndicator.adaptive(
        onRefresh: widget.onRefresh!,
        color: c.fg,
        backgroundColor: c.surfaceRaised,
        edgeOffset: top + 60,
        child: scroll,
      );
    }
    return Scaffold(
      body: Stack(
        children: [
          scroll,
          Positioned(
            left: 0,
            right: 0,
            top: 0,
            child: ClipRect(
              child: Frosted(
                filter: ImageFilter.blur(sigmaX: _scrolled ? 20 : 0, sigmaY: _scrolled ? 20 : 0),
                child: AnimatedContainer(
                  duration: Motion.of(context, Motion.base),
                  padding: EdgeInsets.only(top: top, left: 8, right: 8),
                  height: top + 56,
                  decoration: BoxDecoration(
                    color: _scrolled ? c.canvas.withValues(alpha: frostedAlpha(context, 0.82)) : c.canvas.withValues(alpha: 0),
                    border: Border(bottom: BorderSide(color: _scrolled ? c.line : Colors.transparent)),
                  ),
                  child: Row(
                    children: [
                      if (widget.showBack && context.canPop())
                        GlassIconButton(icon: AppIcons.back, label: 'Geri', onArtwork: false, onTap: () => context.pop())
                      else
                        const SizedBox(width: 12),
                      const SizedBox(width: 4),
                      Expanded(
                        // The page shows its title in the content at full size. At accessibility text sizes a one-line
                        // bar cannot hold it without shrinking it, so the bar then keeps only its buttons.
                        child: AnimatedOpacity(
                          opacity: widget.title != null && _scrolled && !isAccessibilityText(context) ? 1 : 0,
                          duration: Motion.of(context, Motion.fast),
                          child: Semantics(
                            header: true,
                            child: Text(
                              widget.title ?? '',
                              style: CmType.label(c.fg, size: 16, weight: FontWeight.w600),
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              textAlign: isCupertino(context) ? TextAlign.center : TextAlign.start,
                            ),
                          ),
                        ),
                      ),
                      ...widget.actions,
                      // Keeps an iOS title optically centred when there is a back button but no trailing action.
                      if (isCupertino(context) && widget.actions.isEmpty) const SizedBox(width: 48),
                    ],
                  ),
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}

/// Gutter padding for a sliver body block.
class Gutter extends StatelessWidget {
  const Gutter({super.key, required this.child, this.top = 0, this.bottom = 0});
  final Widget child;
  final double top;
  final double bottom;

  @override
  Widget build(BuildContext context) => Padding(padding: EdgeInsets.fromLTRB(Space.gutter, top, Space.gutter, bottom), child: child);
}

/// Bottom sheet with a title; scrolls and lifts above the keyboard.
/// With [selfScrolling] the builder lays out its own scrolling body (e.g. to keep an action row pinned at the bottom on
/// small screens) and must pad for the bottom safe area itself.
Future<T?> showCmSheet<T>(
  BuildContext context, {
  required String title,
  String? subtitle,
  required WidgetBuilder builder,
  bool selfScrolling = false,
}) {
  return showModalBottomSheet<T>(
    context: context,
    isScrollControlled: true,
    useSafeArea: true,
    useRootNavigator: true,
    builder: (context) {
      final c = context.cm;
      final close = GlassIconButton(icon: AppIcons.close, label: 'Kapat', onArtwork: false, onTap: () => Navigator.of(context).maybePop());
      final header = [
        // Title, text and buttons share one left edge; the close button sits at the end, level with the title's first line.
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(
              child: ConstrainedBox(
                constraints: const BoxConstraints(minHeight: 44),
                child: Align(
                  alignment: Alignment.centerLeft,
                  heightFactor: 1,
                  child: Semantics(
                    header: true,
                    child: Text(title, style: CmType.display(24, color: c.fg)),
                  ),
                ),
              ),
            ),
            const SizedBox(width: 12),
            close,
          ],
        ),
        if (subtitle != null) ...[const SizedBox(height: 6), Text(subtitle, style: CmType.body(c.fgMuted, size: 14.5))],
        const SizedBox(height: 18),
      ];
      if (selfScrolling) {
        return Padding(
          padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(context).bottom),
          child: ConstrainedBox(
            constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(context).height * 0.88),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              mainAxisSize: MainAxisSize.min,
              children: [
                Padding(
                  padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: header),
                ),
                Flexible(child: builder(context)),
              ],
            ),
          ),
        );
      }
      return Padding(
        padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(context).bottom),
        child: ConstrainedBox(
          constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(context).height * 0.88),
          child: SingleChildScrollView(
            padding: EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, math.max(20, MediaQuery.paddingOf(context).bottom + 6)),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              mainAxisSize: MainAxisSize.min,
              children: [...header, builder(context)],
            ),
          ),
        ),
      );
    },
  );
}

Future<bool> confirm(
  BuildContext context, {
  required String title,
  required String body,
  required String action,
  bool destructive = false,
}) async {
  final c = context.cm;
  final cupertino = isCupertino(context);
  final ok = await showAdaptiveDialog<bool>(
    context: context,
    builder: (context) => AlertDialog.adaptive(
      title: Text(title, style: cupertino ? null : CmType.display(22, color: c.fg)),
      content: Text(body, style: cupertino ? null : CmType.body(c.fgMuted, size: 14.5)),
      actionsPadding: cupertino ? null : const EdgeInsets.fromLTRB(16, 0, 16, 16),
      actions: cupertino
          ? [
              CupertinoDialogAction(onPressed: () => Navigator.pop(context, false), child: const Text('Vazgeç')),
              CupertinoDialogAction(
                isDestructiveAction: destructive,
                isDefaultAction: !destructive,
                onPressed: () => Navigator.pop(context, true),
                child: Text(action),
              ),
            ]
          : [
              CmButton(label: 'Vazgeç', variant: ButtonVariant.ghost, onPressed: () => Navigator.pop(context, false)),
              CmButton(
                label: action,
                variant: destructive ? ButtonVariant.outline : ButtonVariant.primary,
                tint: destructive ? Cm.alert : null,
                onPressed: () => Navigator.pop(context, true),
              ),
            ],
    ),
  );
  return ok ?? false;
}

/// One row of an actions sheet: icon, label and what it does; [selected] adds a check.
class SheetRow extends StatelessWidget {
  const SheetRow({super.key, required this.icon, required this.label, required this.onTap, this.hint, this.selected = false});
  final IconData icon;
  final String label;
  final VoidCallback onTap;
  final String? hint;
  final bool selected;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Pressable(
      onTap: onTap,
      semanticLabel: hint == null ? label : '$label. $hint',
      selected: selected ? true : null,
      excludeChildSemantics: true,
      child: Container(
        constraints: const BoxConstraints(minHeight: 58),
        padding: const EdgeInsets.symmetric(vertical: 10),
        child: Row(
          children: [
            Container(
              width: 40,
              height: 40,
              decoration: BoxDecoration(shape: BoxShape.circle, color: selected ? c.solid : c.overlayActive),
              child: Icon(icon, size: 19, color: selected ? c.onSolid : c.fg),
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

/// iOS / macOS conventions (title placement, cancel buttons, alert style).
bool isCupertino(BuildContext context) {
  final p = Theme.of(context).platform;
  return p == TargetPlatform.iOS || p == TargetPlatform.macOS;
}

/// A full-screen stage over a fixed [background]: [top] at the top edge, [bottom] at the bottom (thumb reach). It is at
/// least the screen tall and scrolls instead of overlapping when large text makes the content taller.
class StageScroll extends StatelessWidget {
  const StageScroll({super.key, required this.background, required this.top, required this.bottom});
  final Widget background;
  final Widget top;
  final Widget bottom;

  @override
  Widget build(BuildContext context) => Stack(
    children: [
      Positioned.fill(child: background),
      LayoutBuilder(
        builder: (context, box) => SingleChildScrollView(
          child: ConstrainedBox(
            constraints: BoxConstraints(minHeight: box.maxHeight),
            child: IntrinsicHeight(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [top, const Spacer(), bottom]),
            ),
          ),
        ),
      ),
    ],
  );
}

/// Two columns whose rows take the height their content needs (a grid with a fixed aspect ratio would clip large text).
class TwoColumnWrap extends StatelessWidget {
  const TwoColumnWrap({super.key, required this.children, this.spacing = 10});
  final List<Widget> children;
  final double spacing;

  @override
  Widget build(BuildContext context) => Column(
    children: [
      for (var i = 0; i < children.length; i += 2)
        Padding(
          padding: EdgeInsets.only(bottom: i + 2 < children.length ? spacing : 0),
          child: IntrinsicHeight(
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Expanded(child: children[i]),
                SizedBox(width: spacing),
                Expanded(child: i + 1 < children.length ? children[i + 1] : const SizedBox.shrink()),
              ],
            ),
          ),
        ),
    ],
  );
}

/// A leading visual + content (+ an optional trailing control) side by side; stacked at accessibility text sizes so
/// long words never squeeze into a narrow column (the text keeps its full size either way).
class AdaptiveRow extends StatelessWidget {
  const AdaptiveRow({
    super.key,
    this.leading,
    required this.content,
    this.trailing,
    this.spacing = 12,
    this.crossAxisAlignment = CrossAxisAlignment.center,
  });
  final Widget? leading;
  final Widget content;
  final Widget? trailing;
  final double spacing;
  final CrossAxisAlignment crossAxisAlignment;

  @override
  Widget build(BuildContext context) {
    if (isAccessibilityText(context)) {
      return Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (leading != null) ...[leading!, SizedBox(height: spacing)],
          content,
          if (trailing != null) ...[SizedBox(height: spacing), trailing!],
        ],
      );
    }
    return Row(
      crossAxisAlignment: crossAxisAlignment,
      children: [
        if (leading != null) ...[leading!, SizedBox(width: spacing)],
        Expanded(child: content),
        if (trailing != null) ...[SizedBox(width: spacing), trailing!],
      ],
    );
  }
}
