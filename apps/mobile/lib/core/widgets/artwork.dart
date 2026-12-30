import 'dart:math' as math;
import 'dart:ui' show ImageFilter, TileMode;

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../../data/models.dart';
import '../theme/tokens.dart';

/// Poster/backdrop that fades in once decoded and degrades to a quiet placeholder (web `shared/ui/Artwork`).
/// Artwork is decorative unless [semanticLabel] is given: the surrounding card already names the title.
class Artwork extends StatelessWidget {
  const Artwork(
    this.url, {
    super.key,
    this.fit = BoxFit.cover,
    this.alignment = Alignment.center,
    this.semanticLabel,
    this.cacheWidth,
    this.cacheHeight,
  });

  final String? url;
  final BoxFit fit;
  final Alignment alignment;
  final String? semanticLabel;

  /// Decode at roughly the displayed size to keep memory low in long grids.
  final int? cacheWidth;
  final int? cacheHeight;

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
      cacheHeight: cacheHeight,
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

/// A title's still filling a tall area: the small picture at once, the full-resolution one over it when it arrives.
/// Falls back to the poster.
class Still extends StatelessWidget {
  const Still(this.media, {super.key, this.alignment = Alignment.center});
  final MediaSummary media;
  final Alignment alignment;

  @override
  Widget build(BuildContext context) {
    final url = media.stillUrl;
    final fade = Motion.of(context, Motion.slow);
    // Sharp on a tall screen without decoding a 4K frame (a full one takes about 33 MB).
    final height = math.min(MediaQuery.sizeOf(context).height * MediaQuery.devicePixelRatioOf(context), 1700).round();
    return Stack(
      fit: StackFit.expand,
      children: [
        Artwork(media.backdropSmallUrl ?? media.posterSmallUrl, alignment: alignment),
        if (url != null)
          Image(
            image: ResizeImage(NetworkImage(url), height: height, policy: ResizeImagePolicy.fit),
            fit: BoxFit.cover,
            alignment: alignment,
            excludeFromSemantics: true,
            gaplessPlayback: true,
            frameBuilder: (_, child, frame, sync) =>
                sync ? child : AnimatedOpacity(opacity: frame == null ? 0 : 1, duration: fade, curve: Motion.standard, child: child),
            errorBuilder: (_, _, _) => const SizedBox.shrink(),
          ),
      ],
    );
  }
}

/// White status bar icons while this lies under them: a still is dark at the top in both themes.
class OverStill extends StatelessWidget {
  const OverStill({super.key, required this.child});
  final Widget child;

  @override
  Widget build(BuildContext context) => AnnotatedRegion<SystemUiOverlayStyle>(value: SystemUiOverlayStyle.light, child: child);
}

/// The light a picture throws on the page around it: the same still, out of focus and dimmed, over the canvas.
class Ambient extends StatelessWidget {
  const Ambient(this.url, {super.key});
  final String? url;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return IgnorePointer(
      child: ExcludeSemantics(
        child: AnimatedSwitcher(
          duration: Motion.of(context, Motion.crossfade),
          child: RepaintBoundary(
            key: ValueKey(url),
            child: Stack(
              fit: StackFit.expand,
              children: [
                ColoredBox(color: c.canvas),
                if (url != null)
                  ClipRect(
                    child: Opacity(
                      opacity: c.isDark ? 0.6 : 0.3,
                      child: ImageFiltered(
                        imageFilter: ImageFilter.blur(sigmaX: 55, sigmaY: 55, tileMode: TileMode.mirror),
                        child: Transform.scale(scale: 1.3, child: Artwork(url, cacheWidth: 240)),
                      ),
                    ),
                  ),
                DecoratedBox(
                  decoration: BoxDecoration(
                    gradient: LinearGradient(
                      begin: Alignment.topCenter,
                      end: Alignment.bottomCenter,
                      colors: [c.canvas.withValues(alpha: 0.3), c.canvas.withValues(alpha: 0.62)],
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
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
