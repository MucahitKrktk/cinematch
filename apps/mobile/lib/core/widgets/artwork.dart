import 'package:flutter/material.dart';

import '../theme/tokens.dart';

/// Poster/backdrop that fades in once decoded and degrades to a quiet placeholder (web `shared/ui/Artwork`).
/// Artwork is decorative unless [semanticLabel] is given: the surrounding card already names the title.
class Artwork extends StatelessWidget {
  const Artwork(this.url, {super.key, this.fit = BoxFit.cover, this.alignment = Alignment.center, this.semanticLabel, this.cacheWidth});

  final String? url;
  final BoxFit fit;
  final Alignment alignment;
  final String? semanticLabel;

  /// Decode at roughly the displayed size to keep memory low in long grids.
  final int? cacheWidth;

  @override
  Widget build(BuildContext context) {
    final placeholder = _Placeholder(label: semanticLabel);
    final src = url;
    if (src == null || src.isEmpty) return placeholder;
    final fade = Motion.of(context, Motion.slow);
    return Image.network(
      src,
      fit: fit,
      alignment: alignment,
      width: double.infinity,
      height: double.infinity,
      cacheWidth: cacheWidth,
      semanticLabel: semanticLabel,
      excludeFromSemantics: semanticLabel == null,
      gaplessPlayback: true,
      frameBuilder: (context, child, frame, sync) {
        if (sync) return child;
        return Stack(
          fit: StackFit.expand,
          children: [
            placeholder,
            AnimatedOpacity(opacity: frame == null ? 0 : 1, duration: fade, curve: Motion.standard, child: child),
          ],
        );
      },
      errorBuilder: (_, _, _) => placeholder,
    );
  }
}

class _Placeholder extends StatelessWidget {
  const _Placeholder({this.label});
  final String? label;

  @override
  Widget build(BuildContext context) {
    final dark = context.cm.isDark;
    return Semantics(
      label: label,
      image: label != null,
      child: DecoratedBox(
        decoration: BoxDecoration(
          gradient: RadialGradient(
            center: const Alignment(-0.4, -0.6),
            radius: 1.2,
            colors: dark ? const [Color(0xFF26272C), Color(0xFF0D0E11)] : const [Color(0xFFE9E3D9), Color(0xFFD9D1C4)],
          ),
        ),
        child: const SizedBox.expand(),
      ),
    );
  }
}

/// Bottom-up scrim so text on artwork stays readable (`media-scrim`).
class Scrim extends StatelessWidget {
  const Scrim({
    super.key,
    this.from = Alignment.bottomCenter,
    this.to = Alignment.topCenter,
    this.stops = const [0, 0.55, 1],
    this.strength = 0.92,
  });
  final Alignment from;
  final Alignment to;
  final List<double> stops;
  final double strength;

  @override
  Widget build(BuildContext context) => IgnorePointer(
    child: DecoratedBox(
      decoration: BoxDecoration(
        gradient: LinearGradient(
          begin: from,
          end: to,
          stops: stops,
          colors: [
            Cm.mediaScrim.withValues(alpha: strength),
            Cm.mediaScrim.withValues(alpha: strength * 0.45),
            Cm.mediaScrim.withValues(alpha: 0),
          ],
        ),
      ),
      child: const SizedBox.expand(),
    ),
  );
}
