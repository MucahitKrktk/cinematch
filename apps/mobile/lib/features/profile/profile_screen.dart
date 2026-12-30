import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/util/format.dart';
import '../../core/util/text_size.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/media_cards.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/paging.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import '../library/library_row.dart';
import 'taste_widgets.dart';
import '../../core/theme/app_icons.dart';

class ProfileScreen extends StatelessWidget {
  const ProfileScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return Scaffold(
      body: Loader<(Profile, PageOf<(Review, MediaSummary)>, FollowingPage, PageOf<LibraryItem>)>(
        reloadKey: app.revision,
        load: () async =>
            (await app.api.profile(), await app.api.myReviews(), await app.api.following(), await app.api.library(LibraryView.taste)),
        builder: (context, data, reload) {
          final (profile, reviews, following, taste) = data;
          final light = profile.taste.representative.where((m) => m.backdropSmallUrl != null).firstOrNull;
          return Stack(
            children: [
              Positioned.fill(child: Ambient(light?.backdropSmallUrl)),
              RefreshIndicator.adaptive(
                onRefresh: reload,
                color: context.cm.fg,
                backgroundColor: context.cm.surfaceRaised,
                child: CustomScrollView(
                  slivers: [
                    SliverToBoxAdapter(child: _Portrait(profile: profile)),
                    if (taste.items.isNotEmpty) SliverToBoxAdapter(child: _TasteRow(page: taste)),
                    SliverToBoxAdapter(child: _Following(page: following)),
                    SliverToBoxAdapter(child: _MyReviews(reviews: reviews)),
                    SliverToBoxAdapter(child: SizedBox(height: bottomClearance(context, 32))),
                  ],
                ),
              ),
            ],
          );
        },
      ),
    );
  }
}

/// Who you are, told by your films: the genres as glass spheres, then the name and one sentence.
class _Portrait extends StatelessWidget {
  const _Portrait({required this.profile});
  final Profile profile;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final top = MediaQuery.paddingOf(context).top;
    final taste = profile.taste;
    final counts = profile.counts;
    final starting = taste.stage == TasteStage.starting || taste.topGenres.isEmpty;
    void openGenre(String g) => context.go(Uri(path: '/discover', queryParameters: {'genre': g}).toString());
    Widget count(int n, String label, String view) => Pressable(
      onTap: () => context.go('/library?view=$view'),
      semanticLabel: '$n $label, Filmlerim’de aç',
      excludeChildSemantics: true,
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 10),
        child: Text.rich(
          TextSpan(
            children: [
              TextSpan(text: '$n', style: CmType.number(c.fg, size: 17)),
              TextSpan(text: ' $label', style: CmType.label(c.fgMuted, size: 15)),
            ],
          ),
        ),
      ),
    );
    return Padding(
      padding: EdgeInsets.only(top: top + 4, bottom: 28),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Stack(
            children: [
              if (starting)
                const SizedBox(height: 60, width: double.infinity)
              else if (isAccessibilityText(context))
                Padding(
                  padding: const EdgeInsets.fromLTRB(Space.gutter, 56, Space.gutter, 0),
                  child: Column(
                    children: [for (final g in taste.topGenres) ShareBar(label: g.name, value: g.share, onTap: () => openGenre(g.name))],
                  ),
                )
              else
                Padding(
                  padding: const EdgeInsets.fromLTRB(8, 34, 8, 0),
                  child: GenreSpheres(genres: taste.topGenres, stills: taste.representative, onTap: openGenre),
                ),
              Positioned(
                right: 12,
                top: 0,
                child: GlassIconButton(
                  icon: AppIcons.settings,
                  label: 'Ayarlar',
                  onArtwork: false,
                  onTap: () => context.push('/profile/settings'),
                ),
              ),
            ],
          ),
          Gutter(
            top: 22,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Semantics(
                  header: true,
                  child: DisplayHeading(profile.displayName, style: CmType.display(heroSize(profile.displayName, max: 47), color: c.fg)),
                ),
                const SizedBox(height: 10),
                Text(
                  starting ? 'Birkaç yapım kaydır; zevkinin portresi burada belirsin.' : tasteSummary(taste),
                  style: CmType.body(c.fg, size: 17, height: 1.45),
                ),
                const SizedBox(height: 6),
                Text('${monthYear(profile.memberSince)} tarihinden beri CineMatch’te', style: CmType.meta(c.fgMuted, size: 14)),
                const SizedBox(height: 8),
                Wrap(
                  spacing: 18,
                  children: [
                    count(counts.watchlist, 'listende', 'watchlist'),
                    count(counts.watched, 'izledin', 'watched'),
                    count(counts.loved, 'sevdin', 'loved'),
                  ],
                ),
                if (taste.stage == TasteStage.starting) ...[
                  const SizedBox(height: 12),
                  CmButton(label: 'Kaydırmaya başla', icon: AppIcons.swipe(), onPressed: () => context.go('/swipe')),
                ],
                if (taste.movieShare case final share? when share > 0 && share < 1) ...[
                  const SizedBox(height: 18),
                  TypeSplit(movieShare: share),
                ],
                if (taste.lessPreferred.isNotEmpty || taste.averageRating != null) ...[
                  const SizedBox(height: 16),
                  Text(
                    [
                      if (taste.averageRating != null)
                        '${taste.ratedCount} yapıma ortalama ${formatRating(taste.averageRating!)} puan verdin.',
                      if (taste.lessPreferred.isNotEmpty) 'Daha az yöneldiklerin: ${taste.lessPreferred.map(trLower).join(', ')}.',
                    ].join(' '),
                    style: CmType.body(c.fgMuted, size: 14.5),
                  ),
                ],
              ],
            ),
          ),
        ],
      ),
    );
  }
}

/// "Zevkini oluşturanlar": what was swiped right without having been watched. Every one can be taken back.
class _TasteRow extends StatelessWidget {
  const _TasteRow({required this.page});
  final PageOf<LibraryItem> page;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(bottom: 36),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SectionHeader(
          LibraryView.taste.label,
          subtitle: '“Bana göre” dediğin ${page.totalCount} yapım.',
          onMore: () => context.push('/profile/taste'),
        ),
        const SizedBox(height: Space.headerGap),
        ScrollRow(
          height: 150,
          gap: 10,
          itemCount: page.items.length,
          itemBuilder: (context, i) => StillCard(media: page.items[i].media, width: rowCardWidth(context, 150)),
        ),
      ],
    ),
  );
}

/// The whole of "Zevkini oluşturanlar", where a title that does not fit any more is taken out.
class TasteTitlesScreen extends StatelessWidget {
  const TasteTitlesScreen({super.key});

  Future<void> _remove(BuildContext context, MediaSummary m) async {
    final app = AppScope.read(context);
    final messenger = ScaffoldMessenger.of(context);
    try {
      await app.interact(m.id, InteractionAction.clearReaction, source: InteractionSource.library);
      showMessageOn(
        messenger,
        '${m.title} zevkinden çıkarıldı.',
        onAction: () => app.interact(m.id, InteractionAction.like, source: InteractionSource.library),
      );
    } catch (e) {
      showMessageOn(messenger, errorMessage(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final c = context.cm;
    return CmPage(
      title: LibraryView.taste.label,
      slivers: [
        SliverToBoxAdapter(
          child: Gutter(
            bottom: 18,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Semantics(
                  header: true,
                  child: DisplayHeading(LibraryView.taste.label, style: CmType.display(34, color: c.fg)),
                ),
                const SizedBox(height: 8),
                Text(
                  'Sağa kaydırdıkların. Önerilerin bunlara bakarak şekillenir; sana uymayanı çıkarabilirsin.',
                  style: CmType.body(c.fgMuted, size: 15.5),
                ),
              ],
            ),
          ),
        ),
        SliverToBoxAdapter(
          child: PagedSection<LibraryItem>(
            fetch: (page) => app.api.library(LibraryView.taste, page: page),
            keyOf: (i) => i.media.id,
            empty: (_) => EmptyState(icon: AppIcons.forMe, title: LibraryView.taste.emptyTitle, body: LibraryView.taste.emptyBody),
            itemBuilder: (context, item) {
              final m = item.media;
              final state = app.knows(m.id) ? app.stateOf(m.id) : item.state;
              if (!inView(state, LibraryView.taste)) return const SizedBox.shrink();
              return Gutter(
                bottom: 14,
                child: Row(
                  children: [
                    Expanded(
                      child: Pressable(
                        onTap: () => openMedia(context, m.id),
                        semanticLabel: '${m.title}, ${formatMeta(m)}',
                        excludeChildSemantics: true,
                        child: Row(
                          children: [
                            PosterThumb(m.posterSmallUrl, width: 54),
                            const SizedBox(width: 14),
                            Expanded(
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Text(m.title, style: CmType.label(c.fg, size: 16, weight: FontWeight.w600), maxLines: 2),
                                  Text(formatMeta(m), style: CmType.meta(c.fgMuted), maxLines: 1),
                                ],
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                    GlassIconButton(
                      icon: AppIcons.remove,
                      label: '${m.title}: zevkimden çıkar',
                      onArtwork: false,
                      onTap: () => _remove(context, m),
                    ),
                  ],
                ),
              );
            },
          ),
        ),
      ],
    );
  }
}

class _Following extends StatelessWidget {
  const _Following({required this.page});
  final FollowingPage page;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Gutter(
      bottom: 36,
      child: Pressable(
        onTap: () => context.push('/profile/following'),
        semanticLabel: 'Takip ettiklerim: ${page.followingCount} takip ettiğin, ${page.followerCount} takipçin',
        excludeChildSemantics: true,
        child: Container(
          padding: const EdgeInsets.all(16),
          decoration: BoxDecoration(
            color: c.surface,
            borderRadius: BorderRadius.circular(Radii.card),
            border: Border.all(color: c.line),
          ),
          child: Row(
            children: [
              Icon(AppIcons.people, size: 20, color: c.fg),
              const SizedBox(width: 14),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text('Takip ettiklerim', style: CmType.label(c.fg, size: 15.5, weight: FontWeight.w600)),
                    const SizedBox(height: 2),
                    Text('${page.followingCount} takip ettiğin · ${page.followerCount} takipçin', style: CmType.meta(c.fgMuted)),
                  ],
                ),
              ),
              Icon(AppIcons.disclosure, size: 18, color: c.fgSubtle),
            ],
          ),
        ),
      ),
    );
  }
}

class _MyReviews extends StatelessWidget {
  const _MyReviews({required this.reviews});

  /// The first page; [PageOf.totalCount] is how many reviews there are in all.
  final PageOf<(Review, MediaSummary)> reviews;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Padding(
      padding: const EdgeInsets.only(bottom: 28),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SectionHeader('Yorumlarım', subtitle: reviews.totalCount == 0 ? null : '${reviews.totalCount} yorum'),
          const SizedBox(height: 14),
          PagedSection<(Review, MediaSummary)>(
            initial: reviews,
            fetch: (page) => AppScope.read(context).api.myReviews(page: page),
            keyOf: (e) => e.$1.id,
            autoLoad: false,
            moreLabel: 'Daha fazla yorum',
            empty: (context) => EmptyState(
              title: 'Henüz yorum yazmadın',
              body: 'İzlediğin bir yapımın detayında düşüncelerini paylaşabilirsin.',
              icon: AppIcons.reviews,
            ),
            itemBuilder: (context, e) {
              final (r, m) = e;
              return Gutter(
                bottom: 12,
                child: Pressable(
                  onTap: () => openMedia(context, m.id),
                  semanticLabel: '${m.title} için yorumun: ${r.body}',
                  excludeChildSemantics: true,
                  child: Container(
                    padding: const EdgeInsets.all(12),
                    decoration: BoxDecoration(
                      color: c.surface.withValues(alpha: 0.6),
                      borderRadius: BorderRadius.circular(Radii.card),
                      border: Border.all(color: c.line),
                    ),
                    child: Row(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        SizedBox(
                          width: 52,
                          child: AspectRatio(
                            aspectRatio: 2 / 3,
                            child: ClipRRect(borderRadius: BorderRadius.circular(6), child: Artwork(m.posterSmallUrl, cacheWidth: 120)),
                          ),
                        ),
                        const SizedBox(width: 12),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Row(
                                children: [
                                  Expanded(
                                    child: Text(
                                      m.title,
                                      style: CmType.label(c.fg, size: 15, weight: FontWeight.w600),
                                      maxLines: 1,
                                      overflow: TextOverflow.ellipsis,
                                    ),
                                  ),
                                  if (r.rating != null) RatingBadge(r.rating!.toDouble(), size: 12.5),
                                ],
                              ),
                              const SizedBox(height: 4),
                              Text(
                                r.body,
                                style: CmType.body(c.fgMuted, size: 14, height: 1.4),
                                maxLines: 3,
                                overflow: TextOverflow.ellipsis,
                              ),
                              const SizedBox(height: 4),
                              Text(
                                [
                                  relativeTime(r.createdAt),
                                  if (r.containsSpoilers) 'spoiler',
                                  if (r.isHidden) 'kurallara aykırı bulunduğu için kaldırıldı',
                                ].join(' · '),
                                style: CmType.meta(c.fgSubtle, size: 12),
                              ),
                            ],
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              );
            },
          ),
        ],
      ),
    );
  }
}
