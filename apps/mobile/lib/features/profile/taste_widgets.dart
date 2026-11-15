import 'package:flutter/material.dart';

import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../data/models.dart';

/// One italic sentence about a taste profile ("Dram ve bilim kurgu sende öne çıkıyor. …").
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
              Flexible(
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
                  child: Container(height: 5, color: c.isDark ? Cm.cream : c.emphasis),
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
