import 'package:flutter/material.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/util/format.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/media_cards.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';

class TrendsScreen extends StatefulWidget {
  const TrendsScreen({super.key});

  @override
  State<TrendsScreen> createState() => _TrendsScreenState();
}

class _TrendsScreenState extends State<TrendsScreen> {
  TrendWindow _window = TrendWindow.week;
  MediaType? _type;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return CmPage(
      title: 'Trendler',
      slivers: [
        SliverToBoxAdapter(
          child: Loader<TrendPage>(
            reloadKey: (_window, _type, app.revision),
            load: () => app.api.trends(_window, _type),
            loading: const Padding(padding: EdgeInsets.all(Space.gutter), child: Skeleton(height: 320)),
            builder: (context, page, _) => Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Gutter(
                  child: EditorialHeader(
                    eyebrow: page.capturedAt == null ? 'TMDB verisi' : 'TMDB verisi · ${relativeTime(page.capturedAt!)} güncellendi',
                    title: 'Trendler',
                    accent: _window == TrendWindow.week ? 'bu hafta yükselenler' : 'bugün konuşulanlar',
                    accentOnNewLine: true,
                    lead: 'Sıralama TMDB’nin; yüzdeler sana ne kadar uyduğunu gösterir.',
                  ),
                ),
                const SizedBox(height: 18),
                Gutter(
                  child: Wrap(
                    spacing: 8,
                    runSpacing: 10,
                    children: [
                      SegmentedControl<TrendWindow>(
                        label: 'Zaman aralığı',
                        options: const [(TrendWindow.day, 'Bugün'), (TrendWindow.week, 'Bu Hafta')],
                        value: _window,
                        onChanged: (w) => setState(() => _window = w),
                      ),
                      SegmentedControl<MediaType?>(
                        label: 'Tür',
                        options: const [(null, 'Genel'), (MediaType.movie, 'Filmler'), (MediaType.tvShow, 'Diziler')],
                        value: _type,
                        onChanged: (t) => setState(() => _type = t),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 22),
                if (page.items.isEmpty)
                  const EmptyState(title: 'Şu an trend listesi boş', body: 'Biraz sonra tekrar bak.')
                else ...[
                  Gutter(
                    child: _Leader(item: page.items.first, window: _window),
                  ),
                  if (page.items.length > 2) ...[
                    const SizedBox(height: 12),
                    Gutter(
                      child: Row(
                        children: [
                          Expanded(child: _Runner(item: page.items[1])),
                          const SizedBox(width: 12),
                          Expanded(child: _Runner(item: page.items[2])),
                        ],
                      ),
                    ),
                  ],
                  const SizedBox(height: 36),
                  const SectionHeader('Sıralamanın devamı'),
                  const SizedBox(height: 12),
                  for (final item in page.items.skip(3)) Gutter(child: _Row(item: item)),
                ],
              ],
            ),
          ),
        ),
      ],
    );
  }
}

class _Leader extends StatelessWidget {
  const _Leader({required this.item, required this.window});
  final TrendItem item;
  final TrendWindow window;

  @override
  Widget build(BuildContext context) {
    final m = item.media;
    return AspectRatio(
      aspectRatio: 1.05,
      child: Stack(
        fit: StackFit.expand,
        children: [
          Pressable(
            onTap: () => openMedia(context, m.id),
            semanticLabel: '1. ${m.title}, ${formatYearType(m)}',
            excludeChildSemantics: true,
            child: Container(
              decoration: BoxDecoration(
                borderRadius: BorderRadius.circular(14),
                border: Border.all(color: Cm.mediaLine.withValues(alpha: 0.12)),
              ),
              clipBehavior: Clip.antiAlias,
              child: Stack(
                fit: StackFit.expand,
                children: [
                  Artwork(m.backdropUrl, alignment: const Alignment(0, -0.3)),
                  const Scrim(stops: [0, 0.55, 1], strength: 1),
                  Positioned(
                    left: 18,
                    right: 18,
                    bottom: 18,
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Eyebrow(window == TrendWindow.week ? 'Haftanın bir numarası' : 'Günün bir numarası', onArtwork: true),
                        const SizedBox(height: 8),
                        Row(
                          crossAxisAlignment: CrossAxisAlignment.end,
                          children: [
                            Text(
                              '1',
                              textScaler: displayScaler(context),

                              style: CmType.display(64, color: Cm.mediaFg, italic: true, weight: FontWeight.w600).copyWith(height: 0.8),
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: Text(
                                m.title,
                                textScaler: displayScaler(context),

                                style: CmType.display(32, color: Cm.mediaFg, weight: FontWeight.w600),
                                maxLines: 2,
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 8),
                        _Meta(item: item, onArtwork: true),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          ),
          Positioned(
            right: 6,
            top: 6,
            child: WatchlistPlus(media: m, source: InteractionSource.trends),
          ),
        ],
      ),
    );
  }
}

class _Runner extends StatelessWidget {
  const _Runner({required this.item});
  final TrendItem item;

  @override
  Widget build(BuildContext context) {
    final m = item.media;
    return AspectRatio(
      aspectRatio: 4 / 5,
      child: Stack(
        fit: StackFit.expand,
        children: [
          Pressable(
            onTap: () => openMedia(context, m.id),
            semanticLabel: '${item.rank}. ${m.title}, ${formatYearType(m)}',
            excludeChildSemantics: true,
            child: Container(
              decoration: BoxDecoration(
                borderRadius: BorderRadius.circular(Radii.card),
                border: Border.all(color: Cm.mediaLine.withValues(alpha: 0.12)),
              ),
              clipBehavior: Clip.antiAlias,
              child: Stack(
                fit: StackFit.expand,
                children: [
                  Artwork(m.backdropSmallUrl, cacheWidth: 500),
                  const Scrim(stops: [0, 0.6, 1], strength: 1),
                  Positioned(
                    left: 12,
                    right: 12,
                    bottom: 12,
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          '${item.rank}',
                          textScaler: displayScaler(context),

                          style: CmType.display(40, color: Cm.mediaFg, italic: true, weight: FontWeight.w600).copyWith(height: 0.85),
                        ),
                        const SizedBox(height: 4),
                        Text(
                          m.title,
                          style: CmType.label(Cm.mediaFg, size: 15, weight: FontWeight.w600),
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                        ),
                        const SizedBox(height: 4),
                        _Meta(item: item, onArtwork: true, compact: true),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          ),
          Positioned(
            right: 2,
            top: 2,
            child: WatchlistPlus(media: m, source: InteractionSource.trends),
          ),
        ],
      ),
    );
  }
}

class _Meta extends StatelessWidget {
  const _Meta({required this.item, this.onArtwork = false, this.compact = false});
  final TrendItem item;
  final bool onArtwork;
  final bool compact;

  @override
  Widget build(BuildContext context) {
    final m = item.media;
    final muted = onArtwork ? Cm.mediaMuted : context.cm.fgMuted;
    return Wrap(
      spacing: 10,
      runSpacing: 6,
      crossAxisAlignment: WrapCrossAlignment.center,
      children: [
        Text(
          compact ? formatYearType(m) : [formatYearType(m), formatGenres(m.genres, 2)].where((s) => s.isNotEmpty).join(' · '),
          style: CmType.meta(muted, size: 12.5),
        ),
        if (m.rating != null) RatingBadge(m.rating!.value, color: onArtwork ? Cm.mediaFg : null, size: 12.5),
        if (item.matchPercent != null && !compact) MatchBadge(item.matchPercent!, compact: true, onPage: !onArtwork),
      ],
    );
  }
}

class _Row extends StatelessWidget {
  const _Row({required this.item});
  final TrendItem item;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final m = item.media;
    return Pressable(
      onTap: () => openMedia(context, m.id),
      semanticLabel: '${item.rank}. ${m.title}, ${formatYearType(m)}',
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 8),
        child: Row(
          children: [
            SizedBox(
              width: 38,
              child: Text(
                '${item.rank}',
                textScaler: displayScaler(context),

                style: CmType.display(30, color: c.fgMuted, italic: true, weight: FontWeight.w600),
                textAlign: TextAlign.center,
              ),
            ),
            const SizedBox(width: 8),
            SizedBox(
              width: 120,
              child: AspectRatio(
                aspectRatio: 16 / 9,
                child: Stack(
                  fit: StackFit.expand,
                  children: [
                    ClipRRect(borderRadius: BorderRadius.circular(8), child: Artwork(m.backdropSmallUrl, cacheWidth: 280)),
                    Positioned(
                      right: -6,
                      top: -6,
                      child: Transform.scale(
                        scale: 0.8,
                        child: WatchlistPlus(media: m, source: InteractionSource.trends),
                      ),
                    ),
                  ],
                ),
              ),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    m.title,
                    style: CmType.label(c.fg, size: 15, weight: FontWeight.w600),
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                  ),
                  const SizedBox(height: 4),
                  _Meta(item: item, compact: true),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}
