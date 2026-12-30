import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../data/api.dart';
import '../../data/models.dart';
import '../theme/tokens.dart';
import '../theme/typography.dart';
import '../util/format.dart';
import '../util/text_size.dart';
import 'artwork.dart';
import 'pressable.dart';
import 'states.dart';
import 'text_blocks.dart';
import '../theme/app_icons.dart';

/// Opens a title inside the current tab, so the tab keeps its own back stack.
void openMedia(BuildContext context, String id) => context.push('${tabRoot(context)}/m/$id');

void openPerson(BuildContext context, String id) => context.push('${tabRoot(context)}/p/$id');

void openNotifications(BuildContext context) => context.push('${tabRoot(context)}/notifications');

/// Member profiles need an account; a guest is told so instead of being moved to another tab.
void openMember(BuildContext context, String id) {
  if (!AppScope.read(context).signedIn) {
    showError(context, const ApiException(ApiErrorKind.signInRequired));
    return;
  }
  context.push('${tabRoot(context)}/u/$id');
}

String tabRoot(BuildContext context) {
  final first = GoRouterState.of(context).matchedLocation.split('/').where((s) => s.isNotEmpty).firstOrNull;
  const tabs = {'home', 'discover', 'swipe', 'library', 'profile'};
  return '/${tabs.contains(first) ? first : 'home'}';
}

/// 2:3 poster card for grids (web `PosterCard`): match badge top-left, rating bottom-right, title + year · type below.
class PosterCard extends StatelessWidget {
  const PosterCard({super.key, required this.media, this.matchPercent, this.onTap});
  final MediaSummary media;
  final int? matchPercent;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final rating = media.rating;
    return Pressable(
      onTap: onTap ?? () => openMedia(context, media.id),
      semanticLabel: [
        media.title,
        formatYearType(media),
        if (rating != null) 'puan ${formatRating(rating.value)}',
        if (matchPercent != null && AppScope.of(context).signedIn) formatMatch(matchPercent!),
      ].join(', '),
      excludeChildSemantics: true,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          AspectRatio(
            aspectRatio: 2 / 3,
            child: Container(
              decoration: BoxDecoration(
                borderRadius: BorderRadius.circular(Radii.card),
                border: Border.all(color: c.line),
              ),
              clipBehavior: Clip.antiAlias,
              child: Stack(
                fit: StackFit.expand,
                children: [
                  Artwork(media.posterSmallUrl, cacheWidth: 360),
                  if (matchPercent != null) Positioned(left: 8, top: 8, child: MatchBadge(matchPercent!, compact: true)),
                  if (rating != null)
                    Positioned(
                      right: 8,
                      bottom: 8,
                      child: Container(
                        padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 4),
                        decoration: BoxDecoration(color: Cm.mediaScrim.withValues(alpha: 0.72), borderRadius: BorderRadius.circular(7)),
                        child: RatingBadge(rating.value, color: Cm.mediaFg, size: 12.5),
                      ),
                    ),
                ],
              ),
            ),
          ),
          const SizedBox(height: 9),
          Text(
            media.title,
            style: CmType.label(c.fg, size: 14.5, weight: FontWeight.w600),
            maxLines: 2,
            overflow: TextOverflow.ellipsis,
          ),
          const SizedBox(height: 2),
          Text(formatYearType(media), style: CmType.meta(c.fgMuted), maxLines: 1, overflow: TextOverflow.ellipsis),
        ],
      ),
    );
  }
}

/// Recommendation card (web `RecommendationCard`): backdrop 1.18:1, match top-left, "+" top-right, text on a scrim.
class BackdropCard extends StatelessWidget {
  const BackdropCard({super.key, required this.item, this.width = 290});
  final Recommended item;
  final double width;

  @override
  Widget build(BuildContext context) {
    final m = item.media;
    return SizedBox(
      width: width,
      child: AspectRatio(
        aspectRatio: 1.18,
        child: Stack(
          fit: StackFit.expand,
          children: [
            Pressable(
              onTap: () => openMedia(context, m.id),
              semanticLabel: [m.title, formatMeta(m), if (AppScope.of(context).signedIn) formatMatch(item.match.percent)].join(', '),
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
                    Artwork(m.backdropSmallUrl ?? m.posterSmallUrl, cacheWidth: 640),
                    const Scrim(stops: [0, 0.6, 1]),
                    Positioned(left: 12, top: 12, child: MatchBadge(item.match.percent)),
                    Positioned(
                      left: 16,
                      right: 16,
                      bottom: 14,
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(m.title, style: CmType.cardTitle(Cm.mediaFg), maxLines: 2, overflow: TextOverflow.ellipsis),
                          const SizedBox(height: 4),
                          Row(
                            children: [
                              Expanded(child: Text(formatMeta(m), style: CmType.meta(Cm.mediaMuted), maxLines: 1)),
                              if (m.rating != null) RatingBadge(m.rating!.value, color: Cm.mediaFg),
                            ],
                          ),
                          if (m.genres.isNotEmpty) ...[
                            const SizedBox(height: 6),
                            Text(
                              formatGenres(m.genres),
                              style: CmType.meta(Cm.mediaMuted, size: 12.5),
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                            ),
                          ],
                        ],
                      ),
                    ),
                  ],
                ),
              ),
            ),
            Positioned(right: 6, top: 6, child: WatchlistPlus(media: m)),
          ],
        ),
      ),
    );
  }
}

/// A still with rounded corners and its title at the top, like the cards of "Filmlerim".
class StillCard extends StatelessWidget {
  const StillCard({super.key, required this.media, this.percent, this.width = 170});
  final MediaSummary media;
  final int? percent;
  final double width;

  @override
  Widget build(BuildContext context) => Pressable(
    onTap: () => openMedia(context, media.id),
    semanticLabel: [media.title, formatMeta(media), if (percent != null && AppScope.of(context).signedIn) formatMatch(percent!)].join(', '),
    excludeChildSemantics: true,
    borderRadius: BorderRadius.circular(Radii.poster),
    child: SizedBox(
      width: width,
      child: ClipRRect(
        borderRadius: BorderRadius.circular(Radii.poster),
        child: Stack(
          fit: StackFit.expand,
          children: [
            Artwork(media.backdropSmallUrl ?? media.posterSmallUrl, cacheHeight: 600),
            const Scrim(from: Alignment.topCenter, to: Alignment.bottomCenter, stops: [0, 0.3, 0.62], strength: 0.7),
            Positioned(
              left: 15,
              right: 15,
              top: 13,
              child: Text(
                media.title,
                style: CmType.label(Cm.mediaFg, size: 15, weight: FontWeight.w600),
                maxLines: 2,
                overflow: TextOverflow.ellipsis,
              ),
            ),
          ],
        ),
      ),
    ),
  );
}

/// Glass "+" that toggles the watchlist from a card (it sits outside the card's link, as on the web).
class WatchlistPlus extends StatelessWidget {
  const WatchlistPlus({super.key, required this.media, this.source = InteractionSource.home});
  final MediaSummary media;
  final InteractionSource source;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final on = app.stateOf(media.id).inWatchlist;
    return Pressable(
      onTap: () async {
        try {
          await app.interact(media.id, on ? InteractionAction.watchlistRemove : InteractionAction.watchlistAdd, source: source);
          if (context.mounted) {
            showMessage(
              context,
              on ? '${media.title} listenden çıkarıldı.' : '${media.title} listene eklendi.',
              onAction: () =>
                  app.interact(media.id, on ? InteractionAction.watchlistAdd : InteractionAction.watchlistRemove, source: source),
            );
          }
        } catch (e) {
          if (context.mounted) showError(context, e);
        }
      },
      semanticLabel: on ? '${media.title}: listemden çıkar' : '${media.title}: listeme ekle',
      toggled: on,
      excludeChildSemantics: true,
      haptic: true,
      borderRadius: BorderRadius.circular(22),
      child: SizedBox.square(
        dimension: 44,
        child: Center(
          child: AnimatedContainer(
            duration: Motion.of(context, Motion.fast),
            width: 34,
            height: 34,
            decoration: BoxDecoration(
              shape: BoxShape.circle,
              color: on ? Cm.white : Cm.mediaScrim.withValues(alpha: 0.45),
              border: Border.all(color: on ? Cm.white : Cm.mediaFg.withValues(alpha: 0.7)),
            ),
            child: Icon(on ? AppIcons.check : AppIcons.add, size: 17, color: on ? Cm.ink : Cm.mediaFg),
          ),
        ),
      ),
    );
  }
}

/// Trending card 1.37:1 with a large rank numeral (web `TrendingCard`).
class TrendingCard extends StatelessWidget {
  const TrendingCard({super.key, required this.media, required this.rank, this.width = 200});
  final MediaSummary media;
  final int rank;
  final double width;

  @override
  Widget build(BuildContext context) => SizedBox(
    width: width,
    child: AspectRatio(
      aspectRatio: 1.37,
      child: Pressable(
        onTap: () => openMedia(context, media.id),
        semanticLabel: '$rank. ${media.title}, ${media.year ?? ''}',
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
              Artwork(media.backdropSmallUrl ?? media.posterSmallUrl, cacheWidth: 480),
              const Scrim(stops: [0, 0.5, 1]),
              Positioned(
                left: 12,
                right: 12,
                bottom: 10,
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.end,
                  children: [
                    // A numeral inside a fixed-size card: capped with displayScaler (our choice, see there).
                    Text(
                      '$rank',
                      textScaler: displayScaler(context),
                      style: CmType.number(Cm.mediaFg, size: 42).copyWith(height: 0.9, letterSpacing: -1.5),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            media.title,
                            style: CmType.label(Cm.mediaFg, size: 14, weight: FontWeight.w600),
                            maxLines: isAccessibilityText(context) ? 2 : 1,
                            overflow: TextOverflow.ellipsis,
                          ),
                          if (media.year != null) Text('${media.year}', style: CmType.meta(Cm.mediaMuted, size: 12)),
                        ],
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    ),
  );
}

/// Discover tile 2.1:1 with a label + chevron (web `DiscoverTile`).
class DiscoverTile extends StatelessWidget {
  const DiscoverTile({super.key, required this.label, required this.imageUrl, required this.onTap, this.width = 230});
  final String label;
  final String? imageUrl;
  final VoidCallback onTap;
  final double width;

  @override
  Widget build(BuildContext context) => SizedBox(
    width: width,
    child: AspectRatio(
      aspectRatio: 2.1,
      child: Pressable(
        onTap: onTap,
        semanticLabel: label,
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
              Artwork(imageUrl, cacheWidth: 520),
              const Scrim(from: Alignment.centerLeft, to: Alignment.centerRight, stops: [0, 0.6, 1], strength: 0.8),
              Padding(
                padding: const EdgeInsets.symmetric(horizontal: 16),
                child: Row(
                  children: [
                    Expanded(child: Text(label, style: CmType.cardTitle(Cm.mediaFg), maxLines: 2)),
                    Icon(AppIcons.disclosure, size: 18, color: Cm.mediaFg),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    ),
  );
}

/// Width of a card in a horizontal row. At accessibility text sizes the card widens (to about two thirds of the
/// screen) so its caption keeps whole words instead of breaking inside them; the row still scrolls sideways.
double rowCardWidth(BuildContext context, double width) {
  if (!isAccessibilityText(context)) return width;
  final wide = MediaQuery.sizeOf(context).width * 0.66;
  return wide > width ? wide : width;
}

/// Height of a horizontal row of [PosterCard]s of [width]: poster + two caption lines at the current text scale.
double posterRowHeight(BuildContext context, double width) => width * 1.5 + 9 + MediaQuery.textScalerOf(context).scale(64);

/// Horizontal row that bleeds to the right edge (web `ScrollRow`).
class ScrollRow extends StatelessWidget {
  const ScrollRow({super.key, required this.height, required this.itemCount, required this.itemBuilder, this.gap = Space.cardGap});
  final double height;
  final int itemCount;
  final IndexedWidgetBuilder itemBuilder;
  final double gap;

  @override
  Widget build(BuildContext context) => SizedBox(
    height: height,
    child: ListView.separated(
      scrollDirection: Axis.horizontal,
      padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
      itemCount: itemCount,
      separatorBuilder: (_, _) => SizedBox(width: gap),
      itemBuilder: itemBuilder,
    ),
  );
}
