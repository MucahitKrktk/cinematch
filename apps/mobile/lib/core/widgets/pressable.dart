import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../theme/tokens.dart';

/// Tap target with the web's press feedback (scale 0.98), a focus outline for keyboard/switch access and proper
/// button semantics. Use it for every custom control instead of GestureDetector.
class Pressable extends StatefulWidget {
  const Pressable({
    super.key,
    required this.child,
    this.onTap,
    this.onLongPress,
    this.semanticLabel,
    this.selected,
    this.toggled,
    this.button = true,
    this.borderRadius = const BorderRadius.all(Radius.circular(Radii.card)),
    this.haptic = false,
    this.excludeChildSemantics = false,
    this.tapPadding = EdgeInsets.zero,
  });

  final Widget child;
  final VoidCallback? onTap;
  final VoidCallback? onLongPress;
  final String? semanticLabel;
  final bool? selected;
  final bool? toggled;
  final bool button;
  final BorderRadius borderRadius;
  final bool haptic;

  /// Extra, invisible touch area around the control, for compact controls whose visible shape is under the 44 pt
  /// minimum (HIG, accessibility). The focus ring and the press animation stay on the visible shape.
  final EdgeInsets tapPadding;
  final bool excludeChildSemantics;

  @override
  State<Pressable> createState() => _PressableState();
}

class _PressableState extends State<Pressable> {
  bool _down = false;
  bool _focused = false;

  void _set(bool v) {
    if (_down != v) setState(() => _down = v);
  }

  @override
  Widget build(BuildContext context) {
    final enabled = widget.onTap != null || widget.onLongPress != null;
    final duration = Motion.of(context, Motion.instant);
    return Semantics(
      // Its own node: a toggle inside a tappable row must stay a separate control for screen readers.
      container: true,
      button: widget.button && enabled,
      enabled: enabled,
      label: widget.semanticLabel,
      selected: widget.selected,
      toggled: widget.toggled,
      excludeSemantics: widget.excludeChildSemantics,
      child: FocusableActionDetector(
        enabled: enabled,
        onShowFocusHighlight: (v) => setState(() => _focused = v),
        actions: {ActivateIntent: CallbackAction<ActivateIntent>(onInvoke: (_) => widget.onTap?.call())},
        child: GestureDetector(
          behavior: HitTestBehavior.opaque,
          onTapDown: enabled ? (_) => _set(true) : null,
          onTapUp: enabled ? (_) => _set(false) : null,
          onTapCancel: () => _set(false),
          onTap: widget.onTap == null
              ? null
              : () {
                  if (widget.haptic) HapticFeedback.selectionClick();
                  widget.onTap!();
                },
          onLongPress: widget.onLongPress,
          child: Padding(
            padding: widget.tapPadding,
            child: AnimatedScale(
              scale: _down ? 0.98 : 1,
              duration: duration,
              curve: Motion.standard,
              child: DecoratedBox(
                position: DecorationPosition.foreground,
                decoration: BoxDecoration(
                  borderRadius: widget.borderRadius,
                  border: _focused ? Border.all(color: context.cm.fg, width: 2) : null,
                ),
                child: widget.child,
              ),
            ),
          ),
        ),
      ),
    );
  }
}
