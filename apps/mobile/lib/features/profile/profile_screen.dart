import 'dart:ui';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/util/format.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/media_cards.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/paging.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import 'taste_widgets.dart';
import '../../core/theme/app_icons.dart';

class ProfileScreen extends StatelessWidget {
  const ProfileScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return Scaffold(
      body: Loader<(Profile, PageOf<(Review, MediaSummary)>, FollowingPage)>(
        reloadKey: app.revision,
        load: () async => (await app.api.profile(), await app.api.myReviews(), await app.api.following()),
        builder: (context, data, reload) {
          final (profile, reviews, following) = data;
          return RefreshIndicator.adaptive(
            onRefresh: reload,
            color: context.cm.fg,
            backgroundColor: context.cm.surfaceRaised,
            child: CustomScrollView(
              slivers: [
                SliverToBoxAdapter(child: _Hero(profile: profile)),
                SliverToBoxAdapter(child: _FilmDna(taste: profile.taste)),
                SliverToBoxAdapter(child: _Following(page: following)),
                SliverToBoxAdapter(child: _MyReviews(reviews: reviews)),
                SliverToBoxAdapter(
                  child: Gutter(
                    top: 8,
                    child: CmButton(
                      label: 'Ayarlar',
                      icon: AppIcons.settings,
                      variant: ButtonVariant.outline,
                      expand: true,
                      onPressed: () => context.push('/profile/settings'),
                    ),
                  ),
                ),
                SliverToBoxAdapter(child: SizedBox(height: bottomClearance(context, 32))),
              ],
            ),
          );
        },
      ),
    );
  }
}

class _Hero extends StatelessWidget {
  const _Hero({required this.profile});
  final Profile profile;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final top = MediaQuery.paddingOf(context).top;
    final backdrop = profile.taste.representative.where((m) => m.backdropSmallUrl != null).firstOrNull?.backdropSmallUrl;
    final counts = profile.counts;
    Widget count(int n, String label, String tab) => Pressable(
      onTap: () => context.go('/library?view=$tab'),
      semanticLabel: '$n $label, kütüphanede aç',
      excludeChildSemantics: true,
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 8),
        child: Text.rich(
          TextSpan(
            children: [
              TextSpan(
                text: '$n',
                style: CmType.display(24, color: c.fg, weight: FontWeight.w600),
              ),
              TextSpan(text: ' $label', style: CmType.body(c.fgMuted, size: 14.5)),
            ],
          ),
        ),
      ),
    );
    return Stack(
      children: [
        if (backdrop != null)
          Positioned.fill(
            child: Opacity(
              opacity: c.isDark ? 0.45 : 0.25,
              child: ImageFiltered(
                imageFilter: ImageFilter.blur(sigmaX: 30, sigmaY: 30, tileMode: TileMode.decal),
                child: Artwork(backdrop, cacheWidth: 400),
              ),
            ),
          ),
        Positioned.fill(
          child: DecoratedBox(
            decoration: BoxDecoration(
              gradient: LinearGradient(
                begin: Alignment.topCenter,
                end: Alignment.bottomCenter,
                colors: [c.canvas.withValues(alpha: 0.2), c.canvas],
              ),
            ),
          ),
        ),
        Padding(
          padding: EdgeInsets.fromLTRB(Space.gutter, top + 12, 8, 24),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Avatar(profile.displayName, size: 88),
                  const Spacer(),
                  GlassIconButton(
                    icon: AppIcons.settings,
                    label: 'Ayarlar',
                    onArtwork: false,
                    onTap: () => context.push('/profile/settings'),
                  ),
                ],
              ),
              const SizedBox(height: 20),
              const Eyebrow('Profil'),
              const SizedBox(height: 8),
              Semantics(
                header: true,
                child: DisplayHeading(
                  profile.displayName,
                  style: CmType.display(38, color: c.fg, weight: FontWeight.w600),
                ),
              ),
              const SizedBox(height: 4),
              Text('${monthYear(profile.memberSince)} tarihinden beri CineMatch’te', style: CmType.meta(c.fgMuted, size: 13.5)),
              const SizedBox(height: 10),
              Wrap(
                spacing: 18,
                children: [
                  count(counts.watched, 'izlenen', 'watched'),
                  count(counts.watchlist, 'izleme listesinde', 'watchlist'),
                  count(counts.favorites, 'favori', 'favorites'),
                ],
              ),
            ],
          ),
        ),
      ],
    );
  }
}

class _FilmDna extends StatelessWidget {
  const _FilmDna({required this.taste});
  final Taste taste;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final (title, accent) = switch (taste.stage) {
      TasteStage.starting => ('Zevk profilin', 'henüz boş'),
      TasteStage.forming => ('Zevk profilin', 'şekilleniyor'),
      TasteStage.strong => ('Zevk profilin', 'belirgin'),
    };
    return Padding(
      padding: const EdgeInsets.only(top: 16, bottom: 40),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Gutter(
            child: EditorialHeader(
              eyebrow: 'Film DNA',
              title: title,
              accent: accent,
              size: 34,
              lead: taste.stage == TasteStage.starting
                  ? 'Birkaç yapım değerlendirdiğinde zevkinin haritası burada belirir.'
                  : '${taste.positiveCount} yapım tercihin zevkini anlamamıza yardımcı oldu.',
            ),
          ),
          if (taste.stage == TasteStage.starting) ...[
            const SizedBox(height: 18),
            Gutter(
              child: Wrap(
                spacing: 10,
                runSpacing: 10,
                children: [
                  CmButton(label: 'Kaydırmaya başla', icon: AppIcons.swipe(), onPressed: () => context.go('/swipe')),
                  CmButton(
                    label: 'Keşfet',
                    icon: AppIcons.discover(),
                    variant: ButtonVariant.outline,
                    onPressed: () => context.go('/discover'),
                  ),
                ],
              ),
            ),
          ] else ...[
            const SizedBox(height: 18),
            Gutter(
              child: Text(tasteSummary(taste), style: CmType.display(22, color: c.fg, italic: true).copyWith(height: 1.35)),
            ),
            const SizedBox(height: 28),
            const SectionHeader('Öne çıkan türler', subtitle: 'Beğenilerin güçlendirir, beğenmediklerin zayıflatır.'),
            const SizedBox(height: 10),
            Gutter(
              child: Column(
                children: [
                  for (final g in taste.topGenres)
                    ShareBar(
                      label: g.name,
                      value: g.share,
                      onTap: () => context.go(Uri(path: '/discover', queryParameters: {'genre': g.name}).toString()),
                    ),
                ],
              ),
            ),
            if (taste.lessPreferred.isNotEmpty) ...[
              const SizedBox(height: 8),
              Gutter(
                child: Text(
                  'Daha az yöneldiklerin: ${taste.lessPreferred.map(trLower).join(', ')}',
                  style: CmType.meta(c.fgMuted, size: 13),
                ),
              ),
            ],
            if (taste.movieShare != null) ...[const SizedBox(height: 26), Gutter(child: TypeSplit(movieShare: taste.movieShare!))],
            if (taste.averageRating != null) ...[
              const SizedBox(height: 18),
              Gutter(
                child: Text(
                  '${taste.ratedCount} yapıma ortalama ${formatRating(taste.averageRating!)} puan verdin.',
                  style: CmType.body(c.fgMuted, size: 14),
                ),
              ),
            ],
            if (taste.representative.isNotEmpty) ...[
              const SizedBox(height: 30),
              const SectionHeader('Zevkini anlatan yapımlar'),
              const SizedBox(height: Space.headerGap),
              ScrollRow(
                height: posterRowHeight(context, 118),
                itemCount: taste.representative.length,
                itemBuilder: (_, i) => SizedBox(width: 118, child: PosterCard(media: taste.representative[i])),
              ),
            ],
          ],
        ],
      ),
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
