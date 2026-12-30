import 'dart:math' as math;

import 'package:flutter/material.dart';

import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/pressable.dart';
import '../../data/models.dart';

/// One sentence about a taste profile ("Dram ve bilim kurgu sende öne çıkıyor. …").
String tasteSummary(Taste t, {bool thirdPerson = false}) {
  final parts = <String>[];
  final top = t.topGenres.take(2).map((g) => trLower(g.name)).toList();
  if (top.isNotEmpty) {
    final names = top.length == 2 ? '${top[0]} ve ${top[1]}' : top.first;
    parts.add('${names[0].toUpperCase()}${names.substring(1)} ${thirdPerson ? 'onda' : 'sende'} öne çıkıyor.');
  }
  if (t.favoriteEra != null) parts.add('Özellikle ${t.favoriteEra} yapımlara daha sık ${thirdPerson ? 'yöneliyor' : 'yöneliyorsun'}.');
  if (t.movieShare != null) {
    if (t.movieShare! >= 0.6) parts.add('Filmlere dizilerden daha çok ${thirdPerson ? 'yöneliyor' : 'yöneliyorsun'}.');
    if (t.movieShare! <= 0.4) parts.add('Dizilere filmlerden daha çok ${thirdPerson ? 'yöneliyor' : 'yöneliyorsun'}.');
  }
  return parts.isEmpty ? 'Zevkin şekillendikçe burada bir özet belirecek.' : parts.join(' ');
}

/// The favourite genres as balls of glass, each holding a still and as big as the genre weighs in the taste.
class GenreSpheres extends StatelessWidget {
  const GenreSpheres({super.key, required this.genres, required this.stills, required this.onTap});
  final List<GenreShare> genres;
  final List<MediaSummary> stills;
  final ValueChanged<String> onTap;

  /// The first in the middle; each next one touches one already there, in the free place nearest the middle. Places
  /// beside count as nearer than places above and below, so the group stays wide and low. Never outside [width].
  static List<Rect> pack(List<double> diameters, double width) {
    const gap = 5.0;
    final placed = <(Offset, double)>[];
    for (final d in diameters) {
      final r = d / 2;
      Offset? best;
      var bestCost = double.infinity;
      for (final (centre, radius) in placed) {
        for (var i = 0; i < 120; i++) {
          final at = centre + Offset.fromDirection(i * math.pi / 60, radius + r + gap);
          if (at.dx.abs() + r > width / 2) continue;
          if (placed.any((p) => (p.$1 - at).distance < p.$2 + r + gap - 0.01)) continue;
          final cost = at.dx * at.dx * 0.5 + at.dy * at.dy * 1.5;
          if (cost < bestCost) (best, bestCost) = (at, cost);
        }
      }
      placed.add((best ?? Offset.zero, r));
    }
    final top = placed.map((p) => p.$1.dy - p.$2).reduce(math.min);
    return [for (final (at, r) in placed) Rect.fromCircle(center: at + Offset(width / 2, -top), radius: r)];
  }

  /// A still of the genre, a different one for each sphere where there are enough.
  List<String?> _pictures() {
    final used = <String>{};
    MediaSummary? pick(String genre) =>
        stills.where((m) => m.genres.contains(genre) && !used.contains(m.id)).firstOrNull ??
        stills.where((m) => !used.contains(m.id)).firstOrNull ??
        stills.where((m) => m.genres.contains(genre)).firstOrNull;
    return [
      for (final g in genres)
        if (pick(g.name) case final m?)
          () {
            used.add(m.id);
            return m.backdropUrl ?? m.posterSmallUrl;
          }()
        else
          null,
    ];
  }

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, box) {
      final most = genres.map((g) => g.share).reduce(math.max);
      final largest = math.min(box.maxWidth * 0.46, 200.0);
      final sizes = [for (final g in genres) math.max(82.0, largest * math.sqrt(most <= 0 ? 1 : g.share / most))];
      final places = pack(sizes, box.maxWidth);
      final pictures = _pictures();
      return SizedBox(
        height: places.map((r) => r.bottom).reduce(math.max),
        child: Stack(
          clipBehavior: Clip.none, // their shadows
          children: [
            for (final (i, g) in genres.indexed)
              Positioned.fromRect(
                rect: places[i],
                child: _Sphere(label: g.name, picture: pictures[i], onTap: () => onTap(g.name)),
              ),
          ],
        ),
      );
    },
  );
}

class _Sphere extends StatelessWidget {
  const _Sphere({required this.label, required this.picture, required this.onTap});
  final String label;
  final String? picture;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, box) {
      final size = box.maxWidth;
      return Pressable(
        onTap: onTap,
        semanticLabel: '$label yapımlarını keşfet',
        excludeChildSemantics: true,
        borderRadius: BorderRadius.circular(size / 2),
        child: DecoratedBox(
          decoration: const BoxDecoration(
            shape: BoxShape.circle,
            boxShadow: [BoxShadow(color: Color(0x59000000), blurRadius: 30, offset: Offset(0, 14))],
          ),
          child: ClipOval(
            child: Stack(
              fit: StackFit.expand,
              children: [
                Transform.scale(scale: 1.12, child: Artwork(picture, cacheHeight: 660)),
                // The curve of the ball: dark towards the edge, light from the upper left.
                const DecoratedBox(
                  decoration: BoxDecoration(
                    gradient: RadialGradient(
                      center: Alignment(-0.1, -0.15),
                      radius: 0.62,
                      stops: [0, 0.62, 0.9, 1],
                      colors: [Color(0x47000000), Color(0x3D000000), Color(0x99000000), Color(0x59FFFFFF)],
                    ),
                  ),
                ),
                const DecoratedBox(
                  decoration: BoxDecoration(
                    gradient: RadialGradient(center: Alignment(-0.48, -0.72), radius: 0.42, colors: [Color(0x8CFFFFFF), Color(0x00FFFFFF)]),
                  ),
                ),
                Center(
                  child: Padding(
                    padding: EdgeInsets.symmetric(horizontal: size * 0.09),
                    child: FittedBox(
                      fit: BoxFit.scaleDown,
                      child: Text(
                        label,
                        style: CmType.label(
                          Cm.white,
                          size: (size * 0.135).clamp(14.0, 25.0),
                          weight: FontWeight.w700,
                        ).copyWith(shadows: const [Shadow(color: Color(0x99000000), blurRadius: 10)]),
                      ),
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      );
    },
  );
}

/// Movie / series split as one thin two-part bar with labels (the only place percentages are shown).
class TypeSplit extends StatelessWidget {
  const TypeSplit({super.key, required this.movieShare});
  final double movieShare;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final movie = (movieShare * 100).round();
    return Semantics(
      label: 'Filmler yüzde $movie, diziler yüzde ${100 - movie}',
      excludeSemantics: true,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(child: Text('Filmler %$movie', style: CmType.label(c.fg, size: 13.5))),
              Expanded(
                child: Text('Diziler %${100 - movie}', style: CmType.label(c.fgMuted, size: 13.5), textAlign: TextAlign.end),
              ),
            ],
          ),
          const SizedBox(height: 8),
          ClipRRect(
            borderRadius: BorderRadius.circular(3),
            child: Row(
              children: [
                Expanded(
                  flex: movie.clamp(1, 99),
                  child: Container(height: 5, color: c.solid),
                ),
                const SizedBox(width: 3),
                Expanded(
                  flex: (100 - movie).clamp(1, 99),
                  child: Container(height: 5, color: c.lineStrong),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}
