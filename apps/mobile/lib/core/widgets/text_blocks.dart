import '../../app/app_state.dart';

import 'dart:ui';

import 'package:flutter/material.dart';

import '../theme/tokens.dart';
import '../theme/typography.dart';
import '../util/text_size.dart';
import '../util/format.dart';
import 'pressable.dart';
import '../theme/app_icons.dart';
import 'glass.dart';

/// "%96 eşleşme" — green tint. [onPage] uses the surface so light theme keeps a dark-green ink.
class MatchBadge extends StatelessWidget {
  const MatchBadge(this.percent, {super.key, this.onPage = false, this.compact = false});
  final int percent;
  final bool onPage;
  final bool compact;

  @override
  Widget build(BuildContext context) {
    // Without an account the percentage is not personal, so it is not shown as a "match" at all.
    if (!AppScope.of(context).signedIn) return const SizedBox.shrink();
    final c = context.cm;
    final lightPage = onPage && !c.isDark;
    final fg = lightPage ? const Color(0xFF1F7A4A) : Cm.match;
    return Container(
      padding: EdgeInsets.symmetric(horizontal: compact ? 7 : 9, vertical: compact ? 3 : 4),
      decoration: BoxDecoration(
        color: lightPage ? const Color(0x1F2EA062) : (onPage ? Cm.matchBg : const Color(0xE00D2418)),
        borderRadius: BorderRadius.circular(6),
        border: Border.all(color: fg.withValues(alpha: 0.35)),
      ),
      child: Text(
        formatMatch(percent),
        style: CmType.number(fg, size: compact ? 11.5 : 12.5, weight: FontWeight.w500),
      ),
    );
  }
}

/// Gold star + one-decimal value, optionally with its source ("TMDB").
class RatingBadge extends StatelessWidget {
  const RatingBadge(this.value, {super.key, this.source, this.color, this.size = 13});
  final double value;
  final String? source;
  final Color? color;
  final double size;

  @override
  Widget build(BuildContext context) {
    final fg = color ?? context.cm.fg;
    return Semantics(
      label: 'Puan ${formatRating(value)}${source != null ? ', $source' : ''}',
      excludeSemantics: true,
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(AppIcons.starOn, size: size + 3, color: Cm.star),
          const SizedBox(width: 3),
          Text(formatRating(value), style: CmType.number(fg, size: size)),
          if (source != null) ...[const SizedBox(width: 5), Text(source!, style: CmType.meta(fg.withValues(alpha: 0.7), size: size - 1.5))],
        ],
      ),
    );
  }
}

/// Glass chip for genres on artwork.
class GlassChip extends StatelessWidget {
  const GlassChip(this.label, {super.key});
  final String label;

  @override
  Widget build(BuildContext context) => ClipRRect(
    borderRadius: BorderRadius.circular(Radii.pill),
    child: Frosted(
      filter: ImageFilter.blur(sigmaX: 10, sigmaY: 10),
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 11, vertical: 5),
        decoration: BoxDecoration(
          color: Cm.mediaGlass,
          borderRadius: BorderRadius.circular(Radii.pill),
          border: Border.all(color: Cm.mediaLine),
        ),
        child: Text(label, style: CmType.label(Cm.mediaFg, size: 12.5, weight: FontWeight.w500)),
      ),
    ),
  );
}

/// Uppercase, tracked label above a headline.
class Eyebrow extends StatelessWidget {
  const Eyebrow(this.text, {super.key, this.onArtwork = false});
  final String text;
  final bool onArtwork;

  @override
  Widget build(BuildContext context) =>
      Text(trUpper(text), style: CmType.eyebrow(onArtwork ? Cm.mediaMuted : context.cm.fgMuted), maxLines: 2);
}

/// Editorial header: eyebrow, serif title with an italic accent, one sentence.
class EditorialHeader extends StatelessWidget {
  const EditorialHeader({
    super.key,
    this.eyebrow,
    required this.title,
    this.accent,
    this.lead,
    this.size = 38,
    this.onArtwork = false,
    this.accentOnNewLine = false,
    this.inset = 40,
  });
  final String? eyebrow;
  final String title;
  final String? accent;
  final String? lead;
  final double size;
  final bool onArtwork;
  final bool accentOnNewLine;

  /// Horizontal padding around the heading (screen edges included), for [wordFitScaler].
  final double inset;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final fg = onArtwork ? Cm.mediaFg : c.fg;
    final em = onArtwork ? Cm.mediaEmphasis : c.emphasis;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        if (eyebrow != null) ...[Eyebrow(eyebrow!, onArtwork: onArtwork), const SizedBox(height: 12)],
        Semantics(
          header: true,
          child: Text.rich(
            TextSpan(
              children: [
                TextSpan(text: title),
                if (accent != null)
                  TextSpan(
                    text: accentOnNewLine ? '\n$accent' : ' $accent',
                    style: CmType.display(size, color: em, italic: true),
                  ),
              ],
            ),
            style: CmType.display(size, color: fg),
            textScaler: wordFitScaler(context, inset: inset, [
              (title, CmType.display(size, color: fg)),
              if (accent != null) (accent!, CmType.display(size, color: em, italic: true)),
            ]),
          ),
        ),
        if (lead != null) ...[
          const SizedBox(height: 12),
          Text(lead!, style: CmType.body(onArtwork ? Cm.mediaMuted : c.fgMuted, size: 15.5)),
        ],
      ],
    );
  }
}

/// 22px section title + chevron; the whole header is the link when [onMore] is set.
class SectionHeader extends StatelessWidget {
  const SectionHeader(this.title, {super.key, this.onMore, this.subtitle, this.trailing});
  final String title;
  final String? subtitle;
  final VoidCallback? onMore;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final titleRow = Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Flexible(child: Text(title, style: CmType.section(c.fg))),
        if (onMore != null) ...[const SizedBox(width: 4), Icon(AppIcons.disclosure, size: 20, color: c.fgMuted)],
      ],
    );
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.end,
        children: [
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Semantics(
                  header: true,
                  child: onMore == null
                      ? titleRow
                      : Pressable(onTap: onMore, semanticLabel: '$title, tümünü gör', excludeChildSemantics: true, child: titleRow),
                ),
                if (subtitle != null) ...[const SizedBox(height: 4), Text(subtitle!, style: CmType.meta(c.fgMuted))],
              ],
            ),
          ),
          ?trailing,
        ],
      ),
    );
  }
}

/// Initials disc with a serif monogram (no photos in CineMatch).
class Avatar extends StatelessWidget {
  const Avatar(this.name, {super.key, this.size = 44});
  final String name;
  final double size;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    // The disc grows with the text size (up to twice its size) and the monogram is fitted inside it, so the
    // letters are never cut off by the circle.
    final d = size * MediaQuery.textScalerOf(context).scale(1).clamp(1.0, 2.0);
    return ExcludeSemantics(
      child: Container(
        width: d,
        height: d,
        padding: EdgeInsets.all(d * 0.18),
        decoration: BoxDecoration(
          shape: BoxShape.circle,
          color: c.surfaceRaised,
          border: Border.all(color: c.lineStrong),
        ),
        child: FittedBox(
          child: Text(
            initials(name),
            style: CmType.display(size * 0.4, color: c.fg, weight: FontWeight.w600),
            textScaler: TextScaler.noScaling,
          ),
        ),
      ),
    );
  }
}

/// Thin cream bar relative to the strongest row (Film DNA, taste summaries).
class ShareBar extends StatelessWidget {
  const ShareBar({super.key, required this.label, required this.value, this.onTap});
  final String label;
  final double value;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final row = Padding(
      padding: const EdgeInsets.symmetric(vertical: 9),
      child: Row(
        children: [
          SizedBox(
            width: 108,
            child: Text(label, style: CmType.label(c.fg, size: 14), maxLines: 1, overflow: TextOverflow.ellipsis),
          ),
          const SizedBox(width: 12),
          Expanded(
            child: LayoutBuilder(
              builder: (context, box) => Stack(
                children: [
                  Container(
                    height: 4,
                    decoration: BoxDecoration(color: c.line, borderRadius: BorderRadius.circular(2)),
                  ),
                  Container(
                    height: 4,
                    width: box.maxWidth * value.clamp(0.04, 1),
                    decoration: BoxDecoration(
                      borderRadius: BorderRadius.circular(2),
                      gradient: LinearGradient(colors: [Cm.cream.withValues(alpha: 0.35), c.isDark ? Cm.cream : c.emphasis]),
                    ),
                  ),
                ],
              ),
            ),
          ),
          if (onTap != null) ...[const SizedBox(width: 8), Icon(AppIcons.disclosure, size: 16, color: c.fgSubtle)],
        ],
      ),
    );
    return onTap == null
        ? Semantics(label: '$label, ${(value * 100).round()}%', excludeSemantics: true, child: row)
        : Pressable(onTap: onTap, semanticLabel: '$label yapımlarını keşfet', excludeChildSemantics: true, child: row);
  }
}

/// A display heading in a flowing layout: full text size, words kept whole ([wordFitScaler]).
class DisplayHeading extends StatelessWidget {
  const DisplayHeading(this.text, {super.key, required this.style, this.maxLines, this.overflow, this.inset = 40});
  final double inset;
  final String text;
  final TextStyle style;

  /// Applies below accessibility text sizes only; there the heading takes the lines it needs.
  final int? maxLines;
  final TextOverflow? overflow;

  @override
  Widget build(BuildContext context) {
    final large = isAccessibilityText(context);
    return Text(
      text,
      style: style,
      maxLines: large ? null : maxLines,
      overflow: large ? null : overflow,
      textScaler: wordFitScaler(context, [(text, style)], inset: inset),
    );
  }
}
