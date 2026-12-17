import 'package:url_launcher/url_launcher.dart';

import 'dart:ui';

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
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import '../lists/add_to_list_sheet.dart';
import 'audience_section.dart';
import 'availability_section.dart';
import '../../core/theme/app_icons.dart';
import '../../core/widgets/glass.dart';

class DetailScreen extends StatelessWidget {
  const DetailScreen({super.key, required this.id});
  final String id;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.read(context);
    return Scaffold(
      body: Loader<MediaDetail>(
        reloadKey: id,
        load: () async {
          final detail = await app.api.detail(id);
          if (!app.knows(id)) await app.loadState(id);
          return detail;
        },
        loading: const _DetailSkeleton(),
        errorTitle: 'Yapım açılamadı',
        builder: (context, detail, _) => _DetailView(detail: detail),
      ),
    );
  }
}

class _DetailView extends StatefulWidget {
  const _DetailView({required this.detail});
  final MediaDetail detail;

  @override
  State<_DetailView> createState() => _DetailViewState();
}

class _DetailViewState extends State<_DetailView> {
  final _scroll = ScrollController();
  bool _scrolled = false;

  @override
  void initState() {
    super.initState();
    _scroll.addListener(() {
      final s = _scroll.offset > 260;
      if (s != _scrolled) setState(() => _scrolled = s);
    });
  }

  @override
  void dispose() {
    _scroll.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final d = widget.detail;
    final c = context.cm;
    final top = MediaQuery.paddingOf(context).top;
    return Stack(
      children: [
        CustomScrollView(
          controller: _scroll,
          slivers: [
            SliverToBoxAdapter(child: _Hero(detail: d)),
            SliverToBoxAdapter(child: _Actions(detail: d)),
            const SliverToBoxAdapter(child: SizedBox(height: 44)),
            SliverToBoxAdapter(child: _Overview(detail: d)),
            // Without an account the percentage says nothing about the viewer, so the section is left out.
            if (AppScope.of(context).signedIn) SliverToBoxAdapter(child: _MatchSection(detail: d)),
            if (d.credits.isNotEmpty) SliverToBoxAdapter(child: _Credits(credits: d.credits)),
            SliverToBoxAdapter(child: _Facts(detail: d)),
            SliverToBoxAdapter(child: AvailabilitySection(mediaId: d.id)),
            SliverToBoxAdapter(child: AudienceSection(media: d.summary)),
            SliverToBoxAdapter(child: _Similar(mediaId: d.id)),
            SliverToBoxAdapter(child: SizedBox(height: bottomClearance(context, 36))),
          ],
        ),
        // Floating top bar: transparent over the hero, glass with the title once the hero has scrolled away.
        Positioned(
          left: 0,
          right: 0,
          top: 0,
          child: ClipRect(
            child: Frosted(
              filter: ImageFilter.blur(sigmaX: _scrolled ? 20 : 0, sigmaY: _scrolled ? 20 : 0),
              child: AnimatedContainer(
                duration: Motion.of(context, Motion.base),
                height: top + 56,
                padding: EdgeInsets.only(top: top, left: 8, right: 8),
                decoration: BoxDecoration(
                  color: _scrolled ? c.canvas.withValues(alpha: frostedAlpha(context, 0.82)) : Colors.transparent,
                  border: Border(bottom: BorderSide(color: _scrolled ? c.line : Colors.transparent)),
                ),
                child: Row(
                  children: [
                    if (context.canPop())
                      GlassIconButton(icon: AppIcons.back, label: 'Geri', onArtwork: !_scrolled, onTap: () => context.pop()),
                    const SizedBox(width: 4),
                    Expanded(
                      // The hero shows the title at full size; at accessibility sizes the bar keeps only its buttons.
                      child: AnimatedOpacity(
                        opacity: _scrolled && !isAccessibilityText(context) ? 1 : 0,
                        duration: Motion.of(context, Motion.fast),
                        child: Text(
                          d.summary.title,
                          style: CmType.label(c.fg, size: 16, weight: FontWeight.w600),
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          textAlign: isCupertino(context) ? TextAlign.center : TextAlign.start,
                        ),
                      ),
                    ),
                    GlassIconButton(
                      icon: AppIcons.addToList,
                      label: 'Listeye ekle',
                      onArtwork: !_scrolled,
                      onTap: () => showAddToList(context, d.summary),
                    ),
                  ],
                ),
              ),
            ),
          ),
        ),
      ],
    );
  }
}

class _Hero extends StatelessWidget {
  const _Hero({required this.detail});
  final MediaDetail detail;

  @override
  Widget build(BuildContext context) {
    final m = detail.summary;
    final size = MediaQuery.sizeOf(context);
    // At least ~2/3 of the screen; grows with large text so the copy never runs under the top bar.
    return ConstrainedBox(
      constraints: BoxConstraints(minHeight: (size.height * 0.66).clamp(470.0, 620.0)),
      child: Stack(
        alignment: AlignmentDirectional.bottomStart,
        children: [
          Positioned.fill(child: Artwork(m.backdropUrl ?? m.posterUrl, alignment: const Alignment(0, -0.44))),
          const Positioned.fill(child: Scrim(stops: [0, 0.55, 1], strength: 1)),
          const Positioned.fill(
            child: Scrim(from: Alignment.topCenter, to: Alignment.bottomCenter, stops: [0, 0.18, 0.32], strength: 0.6),
          ),
          // Fades into the page so the hero has no seam.
          Positioned(
            left: 0,
            right: 0,
            bottom: 0,
            height: 40,
            child: DecoratedBox(
              decoration: BoxDecoration(
                gradient: LinearGradient(
                  begin: Alignment.bottomCenter,
                  end: Alignment.topCenter,
                  colors: [context.cm.canvas, context.cm.canvas.withValues(alpha: 0)],
                ),
              ),
            ),
          ),
          Padding(
            padding: EdgeInsets.fromLTRB(Space.gutter, MediaQuery.paddingOf(context).top + 72, Space.gutter, 18),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Eyebrow([m.type.label, if (m.year != null) '${m.year}'].join(' · '), onArtwork: true),
                const SizedBox(height: 10),
                Semantics(
                  header: true,
                  child: DisplayHeading(
                    m.title,
                    style: CmType.display(42, color: Cm.mediaFg, weight: FontWeight.w600),
                    maxLines: 3,
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
                if (detail.originalTitle != null) ...[
                  const SizedBox(height: 2),
                  Text(detail.originalTitle!, style: CmType.display(21, color: Cm.mediaEmphasis, italic: true)),
                ],
                const SizedBox(height: 10),
                Text(formatMeta(m), style: CmType.meta(Cm.mediaMuted, size: 14.5)),
                if (m.genres.isNotEmpty) ...[
                  const SizedBox(height: 12),
                  Wrap(spacing: 7, runSpacing: 7, children: [for (final g in m.genres) GlassChip(g)]),
                ],
                const SizedBox(height: 14),
                Wrap(
                  spacing: 14,
                  runSpacing: 8,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  children: [
                    if (m.rating != null)
                      Semantics(
                        label:
                            '${m.rating!.source} puanı ${formatRating(m.rating!.value)}${detail.voteCount != null ? ', ${detail.voteCount} oy' : ''}',
                        excludeSemantics: true,
                        // Wraps so the source and vote count move under the score at large text sizes.
                        child: Wrap(
                          spacing: 6,
                          crossAxisAlignment: WrapCrossAlignment.center,
                          children: [
                            Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Icon(AppIcons.starOn, color: Cm.star, size: 22),
                                const SizedBox(width: 4),
                                Text(formatRating(m.rating!.value), style: CmType.number(Cm.mediaFg, size: 20)),
                              ],
                            ),
                            Text(
                              [m.rating!.source, if (detail.voteCount != null) '${formatCount(detail.voteCount!)} oy'].join(' · '),
                              style: CmType.meta(Cm.mediaMuted),
                            ),
                          ],
                        ),
                      ),
                    MatchBadge(detail.match.percent),
                  ],
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _Actions extends StatelessWidget {
  const _Actions({required this.detail});
  final MediaDetail detail;

  Future<void> _run(BuildContext context, InteractionAction action, String done, InteractionAction undo) async {
    final app = AppScope.read(context);
    try {
      await app.interact(detail.id, action, source: InteractionSource.detail);
      if (context.mounted) showMessage(context, done, onAction: () => app.interact(detail.id, undo, source: InteractionSource.detail));
    } catch (e) {
      if (context.mounted) showError(context, e);
    }
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final s = app.stateOf(detail.id);
    final c = context.cm;
    final title = detail.summary.title;
    return Padding(
      padding: const EdgeInsets.fromLTRB(Space.gutter, 8, Space.gutter, 0),
      child: Column(
        children: [
          if (!s.inWatchlist)
            CmButton(
              label: 'İzleme Listesine Ekle',
              icon: AppIcons.add,
              expand: true,
              size: ButtonSize.lg,
              onPressed: () =>
                  _run(context, InteractionAction.watchlistAdd, '$title izleme listene eklendi.', InteractionAction.watchlistRemove),
            )
          else
            CmButton(
              label: 'İzleme Listemde',
              icon: AppIcons.check,
              variant: ButtonVariant.secondary,
              expand: true,
              size: ButtonSize.lg,
              semanticLabel: 'İzleme listemde. Çıkarmak için dokun.',
              onPressed: () =>
                  _run(context, InteractionAction.watchlistRemove, '$title izleme listenden çıkarıldı.', InteractionAction.watchlistAdd),
            ),
          const SizedBox(height: 10),
          CmButton(
            label: s.isWatched ? 'İzledim' : 'İzledim olarak işaretle',
            icon: s.isWatched ? AppIcons.check : AppIcons.watched,
            variant: ButtonVariant.secondary,
            tint: s.isWatched ? Cm.like : null,
            expand: true,
            semanticLabel: s.isWatched ? 'İzledim, işaretli. Kaldırmak için dokun.' : 'İzledim olarak işaretle',
            onPressed: () => s.isWatched
                ? _run(context, InteractionAction.unwatched, 'İzlediklerinden çıkarıldı.', InteractionAction.watched)
                : _run(context, InteractionAction.watched, 'İzlediklerine eklendi.', InteractionAction.unwatched),
          ),
          _TrailerButton(mediaId: detail.id, title: title),
          const SizedBox(height: 14),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              RoundToggle(
                icon: AppIcons.favorite,
                activeIcon: AppIcons.favoriteOn,
                label: s.isFavorite ? 'Favorilerden çıkar' : 'Favorilere ekle',
                on: s.isFavorite,
                onTap: () => s.isFavorite
                    ? _run(context, InteractionAction.unfavorite, 'Favorilerinden çıkarıldı.', InteractionAction.favorite)
                    : _run(context, InteractionAction.favorite, 'Favorilerine eklendi.', InteractionAction.unfavorite),
              ),
              const SizedBox(width: 6),
              RoundToggle(
                icon: AppIcons.like,
                activeIcon: AppIcons.likeOn,
                label: 'Beğendim',
                on: s.reaction == Reaction.like,
                tint: Cm.like,
                onTap: () => s.reaction == Reaction.like
                    ? _run(context, InteractionAction.clearReaction, 'Beğeni kaldırıldı.', InteractionAction.like)
                    : _run(context, InteractionAction.like, 'Beğendiklerine eklendi.', InteractionAction.clearReaction),
              ),
              const SizedBox(width: 6),
              RoundToggle(
                icon: AppIcons.dislike,
                activeIcon: AppIcons.dislikeOn,
                label: 'Beğenmedim',
                on: s.reaction == Reaction.dislike,
                tint: Cm.dislike,
                onTap: () => s.reaction == Reaction.dislike
                    ? _run(context, InteractionAction.clearReaction, 'Tepki kaldırıldı.', InteractionAction.dislike)
                    : _run(context, InteractionAction.dislike, 'Bunu daha az önereceğiz.', InteractionAction.clearReaction),
              ),
              Container(width: 1, height: 28, margin: const EdgeInsets.symmetric(horizontal: 10), color: c.lineStrong),
              RoundToggle(icon: AppIcons.addToList, label: 'Listeye ekle', on: false, onTap: () => showAddToList(context, detail.summary)),
            ],
          ),
        ],
      ),
    );
  }
}

/// Section wrapper with the Home heading style and the detail page's rhythm.
class DetailSection extends StatelessWidget {
  const DetailSection({super.key, required this.title, required this.child, this.subtitle, this.padded = true, this.trailing});
  final String title;
  final String? subtitle;
  final Widget child;
  final bool padded;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(bottom: 44),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SectionHeader(title, subtitle: subtitle, trailing: trailing),
        const SizedBox(height: Space.headerGap),
        padded ? Gutter(child: child) : child,
      ],
    ),
  );
}

class _Overview extends StatefulWidget {
  const _Overview({required this.detail});
  final MediaDetail detail;

  @override
  State<_Overview> createState() => _OverviewState();
}

class _OverviewState extends State<_Overview> {
  bool _open = false;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final d = widget.detail;
    final overview = d.overview;
    final long = (overview?.length ?? 0) > 260;
    return DetailSection(
      title: 'Özet',
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (d.summary.tagline != null) ...[
            Text('“${d.summary.tagline}”', style: CmType.display(23, color: c.emphasis, italic: true).copyWith(height: 1.2)),
            const SizedBox(height: 12),
          ],
          Text(
            overview ?? 'Bu yapım için henüz bir özet yok.',
            style: CmType.body(overview == null ? c.fgMuted : c.fg, size: 16, height: 1.6),
            maxLines: _open || !long ? null : 5,
            overflow: _open || !long ? null : TextOverflow.ellipsis,
          ),
          if (long)
            Pressable(
              onTap: () => setState(() => _open = !_open),
              semanticLabel: _open ? 'Özeti kısalt' : 'Özetin devamını oku',
              excludeChildSemantics: true,
              child: Padding(
                padding: const EdgeInsets.symmetric(vertical: 12),
                child: Text(
                  _open ? 'Daha az göster' : 'Devamını oku',
                  style: CmType.label(c.fg, size: 14, weight: FontWeight.w600).copyWith(decoration: TextDecoration.underline),
                ),
              ),
            ),
        ],
      ),
    );
  }
}

class _MatchSection extends StatelessWidget {
  const _MatchSection({required this.detail});
  final MediaDetail detail;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final m = detail.match;
    final level = switch (m.confidence) {
      MatchConfidence.none || MatchConfidence.low => 1,
      MatchConfidence.medium => 2,
      MatchConfidence.high => 3,
    };
    final levelLabel = ['Henüz düşük', 'Orta', 'Yüksek'][level - 1];
    return DetailSection(
      title: 'Neden sana uygun?',
      child: AdaptiveRow(
        crossAxisAlignment: CrossAxisAlignment.start,
        spacing: 18,
        leading: Semantics(
          label: 'Yüzde ${m.percent} uygun',
          excludeSemantics: true,
          child: DisplayHeading(
            '%${m.percent}',
            style: CmType.display(54, color: c.fg, weight: FontWeight.w600).copyWith(height: 0.95),
          ),
        ),
        content: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            if (m.reason != null) Text(reasonText(m.reason!, m.confidence), style: CmType.body(c.fg, size: 15)),
            const SizedBox(height: 12),
            Semantics(
              label: 'Tahmin güveni: $levelLabel',
              excludeSemantics: true,
              // Wraps: at large text the label moves under the bars instead of running off the edge.
              child: Wrap(
                spacing: 6,
                runSpacing: 6,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      for (var i = 1; i <= 3; i++)
                        Container(
                          width: 22,
                          height: 4,
                          margin: EdgeInsets.only(right: i < 3 ? 4 : 0),
                          decoration: BoxDecoration(color: i <= level ? Cm.match : c.lineStrong, borderRadius: BorderRadius.circular(2)),
                        ),
                    ],
                  ),
                  Text('Güven: $levelLabel', style: CmType.meta(c.fgMuted, size: 12.5)),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _Credits extends StatelessWidget {
  const _Credits({required this.credits});
  final List<Credit> credits;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return DetailSection(
      title: 'Oyuncular ve Ekip',
      padded: false,
      child: ScrollRow(
        height: posterRowHeight(context, 104),
        itemCount: credits.length,
        gap: 12,
        itemBuilder: (context, i) {
          final p = credits[i];
          final role = p.role == CreditRole.cast ? (p.character ?? 'Oyuncu') : p.role.label;
          return Pressable(
            onTap: () => openPerson(context, p.personId),
            semanticLabel: '${p.name}, $role. Sayfasını aç.',
            excludeChildSemantics: true,
            child: SizedBox(
              width: 104,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  AspectRatio(
                    aspectRatio: 2 / 3,
                    child: Container(
                      decoration: BoxDecoration(
                        color: c.surface,
                        borderRadius: BorderRadius.circular(Radii.card),
                        border: Border.all(color: c.line),
                      ),
                      clipBehavior: Clip.antiAlias,
                      child: p.profileUrl != null
                          ? Artwork(p.profileUrl)
                          : Center(
                              child: Text(
                                initials(p.name),
                                textScaler: displayScaler(context),

                                style: CmType.display(30, color: c.fgMuted, weight: FontWeight.w600),
                              ),
                            ),
                    ),
                  ),
                  const SizedBox(height: 8),
                  Text(
                    p.name,
                    style: CmType.label(c.fg, size: 13.5, weight: FontWeight.w600),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                  Text(role, style: CmType.meta(c.fgMuted, size: 12), maxLines: 1, overflow: TextOverflow.ellipsis),
                ],
              ),
            ),
          );
        },
      ),
    );
  }
}

class _Facts extends StatelessWidget {
  const _Facts({required this.detail});
  final MediaDetail detail;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final m = detail.summary;
    final makers = detail.credits.where((p) => p.role == CreditRole.director || p.role == CreditRole.creator).map((p) => p.name).toList();
    final rows = <(String, String)>[
      ('Tür', m.type.label),
      if (m.year != null) ('Yıl', '${m.year}'),
      if (formatRuntime(m.runtimeMinutes) != null) ('Süre', formatRuntime(m.runtimeMinutes)!),
      if (makers.isNotEmpty) (m.type == MediaType.tvShow ? 'Yaratıcı' : 'Yönetmen', makers.join(', ')),
      if (m.genres.isNotEmpty) ('Türler', m.genres.join(', ')),
      if (detail.externalIds.containsKey('tmdb')) ('Kaynak', 'TMDB'),
    ];
    return DetailSection(
      title: 'Detaylar',
      child: Column(
        children: [
          for (final (k, v) in rows)
            Container(
              padding: const EdgeInsets.symmetric(vertical: 12),
              decoration: BoxDecoration(
                border: Border(bottom: BorderSide(color: c.line)),
              ),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  SizedBox(
                    width: 104,
                    child: Text(trUpper(k), style: CmType.eyebrow(c.fgMuted).copyWith(fontSize: 11, letterSpacing: 1.6)),
                  ),
                  Expanded(child: Text(v, style: CmType.body(c.fg, size: 14.5, height: 1.4))),
                ],
              ),
            ),
        ],
      ),
    );
  }
}

class _Similar extends StatelessWidget {
  const _Similar({required this.mediaId});
  final String mediaId;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.read(context);
    return Loader<List<Recommended>>(
      reloadKey: mediaId,
      load: () => app.api.similar(mediaId),
      loading: const SizedBox(height: 260),
      builder: (context, items, _) => items.isEmpty
          ? const SizedBox.shrink()
          : DetailSection(
              title: 'Sana Benzer Öneriler',
              padded: false,
              child: ScrollRow(
                height: posterRowHeight(context, 132),
                itemCount: items.length,
                itemBuilder: (_, i) => SizedBox(
                  width: 132,
                  child: PosterCard(media: items[i].media, matchPercent: items[i].match.percent),
                ),
              ),
            ),
    );
  }
}

class _DetailSkeleton extends StatelessWidget {
  const _DetailSkeleton();

  @override
  Widget build(BuildContext context) {
    final size = MediaQuery.sizeOf(context);
    return ListView(
      padding: EdgeInsets.zero,
      physics: const NeverScrollableScrollPhysics(),
      children: [
        Skeleton(height: (size.height * 0.66).clamp(470.0, 620.0), radius: 0),
        const Padding(
          padding: EdgeInsets.all(Space.gutter),
          child: Column(children: [Skeleton(height: 52, radius: 26), SizedBox(height: 10), Skeleton(height: 46, radius: 23)]),
        ),
      ],
    );
  }
}

/// "Fragman": shown only when the title has a trailer; opens it in YouTube (the app or the browser).
class _TrailerButton extends StatefulWidget {
  const _TrailerButton({required this.mediaId, required this.title});
  final String mediaId;
  final String title;

  @override
  State<_TrailerButton> createState() => _TrailerButtonState();
}

class _TrailerButtonState extends State<_TrailerButton> {
  Trailer? _trailer;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    try {
      final trailer = await AppScope.read(context).api.trailer(widget.mediaId);
      if (mounted && trailer != null) setState(() => _trailer = trailer);
    } catch (_) {
      // No trailer button is a fine answer to a failed lookup; the page itself is unaffected.
    }
  }

  Future<void> _open() async {
    final opened = await launchUrl(_trailer!.watchUri, mode: LaunchMode.externalApplication).catchError((_) => false);
    if (!opened && mounted) showMessage(context, 'Fragman açılamadı.');
  }

  @override
  Widget build(BuildContext context) {
    if (_trailer == null) return const SizedBox.shrink();
    return Padding(
      padding: const EdgeInsets.only(top: 10),
      child: CmButton(
        label: 'Fragmanı izle',
        icon: AppIcons.play,
        variant: ButtonVariant.secondary,
        expand: true,
        semanticLabel: '${widget.title} fragmanını YouTube’da aç',
        onPressed: _open,
      ),
    );
  }
}
