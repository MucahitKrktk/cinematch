import 'package:flutter/material.dart';

import '../theme/tokens.dart';
import '../theme/typography.dart';
import 'pressable.dart';
import 'page.dart';
import '../util/text_size.dart';
import '../theme/app_icons.dart';
import 'glass.dart';

enum ButtonVariant {
  /// Filled, one per view.
  primary,

  /// The filled button over artwork: white in both themes.
  onArtwork,

  /// Dark glass / surface with a hairline.
  secondary,

  /// Transparent with a hairline (outline).
  outline,

  /// Text only.
  ghost,

  /// Glass over artwork (theme-independent).
  media,
}

enum ButtonSize { sm, md, lg }

/// Web `shared/ui/Button`: fully round, 44px default, press scale. [busy] keeps the width and shows a spinner.
class CmButton extends StatelessWidget {
  const CmButton({
    super.key,
    required this.label,
    this.onPressed,
    this.icon,
    this.variant = ButtonVariant.primary,
    this.size = ButtonSize.md,
    this.expand = false,
    this.busy = false,
    this.tint,
    this.semanticLabel,
  });

  final String label;
  final VoidCallback? onPressed;
  final IconData? icon;
  final ButtonVariant variant;
  final ButtonSize size;
  final bool expand;
  final bool busy;

  /// Optional accent for a "pressed" secondary state (e.g. "İzledim" in green).
  final Color? tint;
  final String? semanticLabel;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final height = switch (size) {
      ButtonSize.sm => 36.0,
      ButtonSize.md => 46.0,
      ButtonSize.lg => 52.0,
    };
    final (Color bg, Color fg, Color? border) = switch (variant) {
      ButtonVariant.primary => (c.solid, c.onSolid, null),
      ButtonVariant.onArtwork => (Cm.white, Cm.ink, null),
      ButtonVariant.secondary => (c.overlayActive, tint ?? c.fg, tint?.withValues(alpha: 0.5) ?? c.lineStrong),
      ButtonVariant.outline => (Colors.transparent, tint ?? c.fg, tint?.withValues(alpha: 0.5) ?? c.lineStrong),
      ButtonVariant.ghost => (Colors.transparent, tint ?? c.fgMuted, null),
      ButtonVariant.media => (Colors.transparent, Cm.mediaFg, null),
    };
    final disabled = onPressed == null && !busy;
    final textStyle = CmType.label(fg, size: size == ButtonSize.sm ? 13.5 : 15, weight: FontWeight.w600);
    final wraps = MediaQuery.textScalerOf(context).scale(10) > 13;
    Widget content = Row(
      mainAxisSize: expand ? MainAxisSize.max : MainAxisSize.min,
      mainAxisAlignment: MainAxisAlignment.center,
      children: [
        if (busy)
          SizedBox.square(dimension: 16, child: CircularProgressIndicator.adaptive(strokeWidth: 2, valueColor: AlwaysStoppedAnimation(fg)))
        else if (icon != null)
          Icon(icon, size: size == ButtonSize.sm ? 16 : 18, color: fg),
        if (busy || icon != null) const SizedBox(width: 8),
        Flexible(
          child: Text(
            label,
            style: textStyle,
            // Larger text sizes may wrap a label over as many lines as it needs; it is never cut off there (an ellipsis
            // would turn an unlimited label back into a single line).
            maxLines: wraps ? null : 1,
            overflow: wraps ? null : TextOverflow.ellipsis,
            textAlign: TextAlign.center,
          ),
        ),
      ],
    );
    content = Container(
      constraints: BoxConstraints(minHeight: height),
      padding: EdgeInsets.symmetric(horizontal: size == ButtonSize.sm ? 14 : 20, vertical: 8),
      alignment: Alignment.center,
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(Radii.pill),
        border: border == null ? null : Border.all(color: border),
      ),
      child: content,
    );
    if (variant == ButtonVariant.media) {
      content = ClipRRect(
        borderRadius: BorderRadius.circular(Radii.pill),
        child: GlassSurface(borderRadius: BorderRadius.circular(Radii.pill), overArtwork: true, child: content),
      );
    }
    return Opacity(
      opacity: disabled ? 0.45 : 1,
      child: Pressable(
        onTap: busy ? null : onPressed,
        // While busy the control is disabled; say why instead of leaving a silent, dimmed button.
        semanticLabel: busy ? '${semanticLabel ?? label}, yükleniyor' : semanticLabel ?? label,
        excludeChildSemantics: true,
        borderRadius: BorderRadius.circular(Radii.pill),
        // The small button is 36 pt tall; its touch area still reaches 44 pt.
        tapPadding: size == ButtonSize.sm ? const EdgeInsets.symmetric(vertical: 4) : EdgeInsets.zero,
        child: content,
      ),
    );
  }
}

/// Round toggle (like / dislike / watchlist): tinted when on, `aria-pressed` semantics, 44px target.
class RoundToggle extends StatelessWidget {
  const RoundToggle({
    super.key,
    required this.icon,
    required this.label,
    required this.on,
    required this.onTap,
    this.tint,
    this.size = 44,
    this.onArtwork = false,
    this.activeIcon,
  });

  final IconData icon;
  final IconData? activeIcon;
  final String label;
  final bool on;
  final VoidCallback? onTap;
  final Color? tint;
  final double size;
  final bool onArtwork;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final accent = tint ?? (onArtwork ? Cm.white : c.fg);
    final idleBg = onArtwork ? Cm.mediaGlass : Colors.transparent;
    final idleFg = onArtwork ? Cm.mediaFg : c.fg;
    final idleBorder = onArtwork ? Cm.mediaLine : c.lineStrong;
    return Tooltip(
      message: label,
      excludeFromSemantics: true,
      child: Pressable(
        onTap: onTap,
        semanticLabel: label,
        toggled: on,
        excludeChildSemantics: true,
        haptic: true,
        borderRadius: BorderRadius.circular(size),
        child: SizedBox.square(
          dimension: size < 44 ? 44 : size,
          child: Center(
            child: AnimatedContainer(
              duration: Motion.of(context, Motion.fast),
              curve: Motion.standard,
              width: size,
              height: size,
              decoration: BoxDecoration(
                shape: BoxShape.circle,
                color: on ? accent.withValues(alpha: 0.18) : idleBg,
                border: Border.all(color: on ? accent.withValues(alpha: 0.6) : idleBorder),
              ),
              child: Icon(on ? (activeIcon ?? icon) : icon, size: size * 0.42, color: on ? accent : idleFg),
            ),
          ),
        ),
      ),
    );
  }
}

/// Small glass icon button over artwork or the canvas (back, close, more).
class GlassIconButton extends StatelessWidget {
  const GlassIconButton({
    super.key,
    required this.icon,
    required this.label,
    required this.onTap,
    this.onArtwork = true,
    this.size = 44,
    this.refract = false,
  });
  final IconData icon;
  final String label;
  final VoidCallback onTap;
  final bool onArtwork;
  final double size;

  /// See [GlassSurface.refract]: only where the button stays put on the screen.
  final bool refract;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Pressable(
      onTap: onTap,
      semanticLabel: label,
      excludeChildSemantics: true,
      borderRadius: BorderRadius.circular(size / 2),
      child: SizedBox.square(
        dimension: size,
        child: GlassSurface(
          borderRadius: BorderRadius.circular(size / 2),
          overArtwork: onArtwork,
          refract: refract,
          child: Center(
            child: Icon(icon, size: size > 48 ? 23 : 21, color: onArtwork ? Cm.mediaFg : c.fg),
          ),
        ),
      ),
    );
  }
}

/// Selectable pill (filters, moods, shortcuts). Selected = filled + check, so it never relies on colour alone.
class PillChip extends StatelessWidget {
  const PillChip({
    super.key,
    required this.label,
    this.selected = false,
    this.onTap,
    this.icon,
    this.onArtwork = false,
    this.trailing,
    this.semanticLabel,
  });
  final String label;

  /// What a screen reader says when the visible text alone does not name the control (e.g. "Sıralama: Popüler").
  final String? semanticLabel;
  final bool selected;
  final VoidCallback? onTap;
  final IconData? icon;
  final bool onArtwork;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final fg = selected ? (onArtwork ? Cm.ink : c.onSolid) : (onArtwork ? Cm.mediaFg : c.fg);
    final bg = selected ? (onArtwork ? Cm.white : c.solid) : (onArtwork ? Cm.mediaGlass : Colors.transparent);
    final border = selected ? (onArtwork ? Cm.white : c.solid) : (onArtwork ? Cm.mediaLine : c.lineStrong);
    return Pressable(
      onTap: onTap,
      semanticLabel: semanticLabel ?? label,
      selected: selected,
      excludeChildSemantics: true,
      borderRadius: BorderRadius.circular(Radii.pill),
      tapPadding: const EdgeInsets.symmetric(vertical: 2),
      child: Container(
        constraints: const BoxConstraints(minHeight: 40),
        padding: const EdgeInsets.symmetric(horizontal: 15, vertical: 8),
        decoration: BoxDecoration(
          color: bg,
          borderRadius: BorderRadius.circular(Radii.pill),
          border: Border.all(color: border),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            if (selected && icon == null) ...[Icon(AppIcons.check, size: 15, color: fg), const SizedBox(width: 6)],
            if (icon != null) ...[Icon(icon, size: 16, color: fg), const SizedBox(width: 7)],
            Flexible(
              child: Text(label, style: CmType.label(fg, size: 14), maxLines: 1, overflow: TextOverflow.ellipsis),
            ),
            if (trailing != null) ...[const SizedBox(width: 6), trailing!],
          ],
        ),
      ),
    );
  }
}

/// Web `SegmentedControl`: rounded track, raised selected segment.
class SegmentedControl<T> extends StatelessWidget {
  const SegmentedControl({super.key, required this.options, required this.value, required this.onChanged, this.label, this.expand = false});
  final List<(T, String)> options;
  final T value;
  final ValueChanged<T> onChanged;
  final String? label;
  final bool expand;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    // At accessibility text sizes the segments become one full-size menu button opening a choice list,
    // instead of squeezing (or shrinking) the labels into a single row.
    if (isAccessibilityText(context)) return _menu(context, c);
    final segments = [for (final (v, text) in options) _segment(context, c, v, text)];
    return Semantics(
      label: label,
      container: true,
      child: Container(
        // Vertical room belongs to each segment's touch area (38 visible + 2×4 = 46 pt).
        padding: const EdgeInsets.symmetric(horizontal: 4),
        decoration: BoxDecoration(
          color: c.surface.withValues(alpha: c.isDark ? 0.7 : 1),
          borderRadius: BorderRadius.circular(Radii.pill),
          border: Border.all(color: c.lineStrong),
        ),
        child: Row(
          mainAxisSize: expand ? MainAxisSize.max : MainAxisSize.min,
          children: segments.map((s) => expand ? Expanded(child: s) : Flexible(child: s)).toList(),
        ),
      ),
    );
  }

  Widget _menu(BuildContext context, CmColors c) {
    final current = options.firstWhere((o) => o.$1 == value, orElse: () => options.first).$2;
    final title = label ?? 'Seç';
    return Pressable(
      onTap: () async {
        final picked = await showCmSheet<T>(
          context,
          title: title,
          builder: (sheet) => Column(
            children: [
              for (final (v, text) in options)
                Pressable(
                  onTap: () => Navigator.pop(sheet, v),
                  semanticLabel: text,
                  selected: v == value,
                  excludeChildSemantics: true,
                  child: Container(
                    padding: const EdgeInsets.symmetric(vertical: 14),
                    decoration: BoxDecoration(
                      border: Border(bottom: BorderSide(color: sheet.cm.line)),
                    ),
                    child: Row(
                      children: [
                        Expanded(
                          child: Text(
                            text,
                            style: CmType.label(sheet.cm.fg, size: 16, weight: v == value ? FontWeight.w600 : FontWeight.w500),
                          ),
                        ),
                        if (v == value) Icon(AppIcons.check, size: 20, color: sheet.cm.fg),
                      ],
                    ),
                  ),
                ),
            ],
          ),
        );
        if (picked != null) onChanged(picked);
      },
      semanticLabel: '$title: $current',
      excludeChildSemantics: true,
      borderRadius: BorderRadius.circular(Radii.control),
      child: Container(
        width: expand ? double.infinity : null,
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 10),
        decoration: BoxDecoration(
          color: c.surface.withValues(alpha: c.isDark ? 0.7 : 1),
          borderRadius: BorderRadius.circular(Radii.control),
          border: Border.all(color: c.lineStrong),
        ),
        child: Row(
          mainAxisSize: expand ? MainAxisSize.max : MainAxisSize.min,
          children: [
            Flexible(
              child: Text('$title: $current', style: CmType.label(c.fg, size: 14, weight: FontWeight.w600)),
            ),
            const SizedBox(width: 8),
            Icon(AppIcons.expand, size: 18, color: c.fgMuted),
          ],
        ),
      ),
    );
  }

  Widget _segment(BuildContext context, CmColors c, T v, String text) {
    final on = v == value;
    return Pressable(
      onTap: () => onChanged(v),
      semanticLabel: text,
      selected: on,
      excludeChildSemantics: true,
      haptic: true,
      borderRadius: BorderRadius.circular(Radii.pill),
      tapPadding: const EdgeInsets.symmetric(vertical: 4),
      child: AnimatedContainer(
        duration: Motion.of(context, Motion.fast),
        constraints: const BoxConstraints(minHeight: 38),
        padding: const EdgeInsets.symmetric(horizontal: 16),
        alignment: Alignment.center,
        decoration: BoxDecoration(
          color: on ? c.surfaceRaised : Colors.transparent,
          borderRadius: BorderRadius.circular(Radii.pill),
          border: Border.all(color: on ? c.lineStrong : Colors.transparent),
        ),
        // Shrinks rather than truncating ("Tü…") when large text meets a narrow segment.
        child: FittedBox(
          fit: BoxFit.scaleDown,
          child: Text(
            text,
            maxLines: 1,
            style: CmType.label(on ? c.fg : c.fgMuted, size: 14, weight: on ? FontWeight.w600 : FontWeight.w500),
          ),
        ),
      ),
    );
  }
}
