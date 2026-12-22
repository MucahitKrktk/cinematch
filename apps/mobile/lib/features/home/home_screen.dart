import 'dart:async';

import 'package:flutter/gestures.dart';
import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../social/activity_widgets.dart';
import '../../app/app_state.dart';
import '../../app/shell.dart';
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
import '../../data/api.dart';
import '../../data/models.dart';
import '../../core/theme/app_icons.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  final _scroll = ScrollController();

  @override
  void initState() {
    super.initState();
    tabReselect[0].addListener(_toTop);
  }

  @override
  void dispose() {
    tabReselect[0].removeListener(_toTop);
    _scroll.dispose();
    super.dispose();
  }

  /// "Ana Sayfa" tapped again: back to the top, smoothly (at once under Reduce Motion).
  void _toTop() {
    if (!_scroll.hasClients || _scroll.offset <= 0) return;
    if (Motion.reduced(context)) {
      _scroll.jumpTo(0);
    } else {
      _scroll.animateTo(0, duration: Motion.slow, curve: Motion.standard);
    }
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return Scaffold(
      body: Loader<HomeFeed>(
        reloadKey: app.revision,
        load: app.api.homeFeed,
        loading: const _HomeSkeleton(),
        builder: (context, feed, reload) => RefreshIndicator.adaptive(
          onRefresh: reload,
          color: context.cm.fg,
          backgroundColor: context.cm.surfaceRaised,
          edgeOffset: MediaQuery.paddingOf(context).top,
          child: CustomScrollView(
            controller: _scroll,
            slivers: [
              SliverToBoxAdapter(child: _Hero(featured: feed.featured)),
              const SliverToBoxAdapter(child: _MoodRow()),
              if (!app.signedIn) ...const [SliverToBoxAdapter(child: SizedBox(height: 28)), SliverToBoxAdapter(child: _GuestInvite())],
              ..._sections(context, feed),
              _GenreShelves(revision: app.revision),
              SliverToBoxAdapter(child: SizedBox(height: bottomClearance(context, 32))),
            ],
          ),
        ),
      ),
    );
  }

  List<Widget> _sections(BuildContext context, HomeFeed feed) {
    final width = MediaQuery.sizeOf(context).width;
    final cardWidth = (width * 0.78).clamp(240.0, 340.0);
    final poster = rowCardWidth(context, 128);
    final trend = rowCardWidth(context, 196);
    final tile = rowCardWidth(context, 220);
    Widget gap([double h = Space.section]) => SliverToBoxAdapter(child: SizedBox(height: h));
    // A guest has no taste profile: the same shelf is offered as what it is, the most loved titles.
    final member = AppScope.of(context).signedIn;
    return [
      if (feed.recommendations.isNotEmpty) ...[
        gap(32),
        SliverToBoxAdapter(
          child: member
              ? SectionHeader('Sana Özel Öneriler', onMore: () => context.go('/discover?sort=match'))
              : SectionHeader('Çok Sevilenler', onMore: () => context.go('/discover')),
        ),
        gap(Space.headerGap),
        SliverToBoxAdapter(
          child: ScrollRow(
            height: cardWidth / 1.18,
            itemCount: feed.recommendations.length,
            itemBuilder: (_, i) => BackdropCard(item: feed.recommendations[i], width: cardWidth),
          ),
        ),
      ],
      if (feed.watchlist.isNotEmpty) ...[
        gap(),
        SliverToBoxAdapter(
          child: SectionHeader(
            'İzleme listen',
            subtitle: '${feed.watchlist.length} yapım seni bekliyor',
            onMore: () => context.go('/library?view=watchlist'),
          ),
        ),
        gap(Space.headerGap),
        SliverToBoxAdapter(
          child: ScrollRow(
            height: posterRowHeight(context, poster),
            itemCount: feed.watchlist.length,
            itemBuilder: (_, i) => SizedBox(
              width: poster,
              child: PosterCard(media: feed.watchlist[i]),
            ),
          ),
        ),
      ],
      gap(),
      SliverToBoxAdapter(child: SectionHeader('Bu Hafta Yükselenler', onMore: () => context.push('/home/trends'))),
      gap(Space.headerGap),
      SliverToBoxAdapter(
        child: ScrollRow(
          height: trend / 1.37,
          itemCount: feed.trending.length,
          itemBuilder: (_, i) => TrendingCard(media: feed.trending[i].media, rank: feed.trending[i].rank, width: trend),
        ),
      ),
      gap(),
      const SliverToBoxAdapter(child: SectionHeader('Keşfet')),
      gap(Space.headerGap),
      SliverToBoxAdapter(
        child: ScrollRow(
          height: tile / 2.1,
          itemCount: feed.collections.length,
          itemBuilder: (_, i) {
            final col = feed.collections[i];
            return DiscoverTile(
              label: col.label,
              imageUrl: col.imageUrl,
              width: tile,
              onTap: () => col.key == 'moods' ? context.push('/tonight') : context.go('/discover?preset=${col.key}'),
            );
          },
        ),
      ),
    ];
  }
}

/// Full-bleed featured backdrops, swiped by hand or picked from the bars. They advance on their own every 9 s until
/// the first touch (never under reduced motion); editorial copy stays put on scrims.
class _Hero extends StatefulWidget {
  const _Hero({required this.featured});
  final List<Recommended> featured;

  @override
  State<_Hero> createState() => _HeroState();
}

class _HeroState extends State<_Hero> {
  // Starts far from zero so it can be swiped backwards from the first title too.
  static const _start = 10000;
  final _pages = PageController(initialPage: _start);
  int _page = _start;
  bool _touched = false;
  Drag? _drag;
  Timer? _timer;

  int get _count => widget.featured.length;
  int get _index => _count == 0 ? 0 : (_page - _start) % _count;

  void _goTo(int page) =>
      Motion.reduced(context) ? _pages.jumpToPage(page) : _pages.animateToPage(page, duration: Motion.slow, curve: Motion.emphasized);

  void _takeOver() {
    _touched = true;
    _timer?.cancel();
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _timer?.cancel();
    if (!Motion.reduced(context) && !_touched && _count > 1) {
      _timer = Timer.periodic(const Duration(seconds: 9), (_) => _goTo(_page + 1));
    }
  }

  @override
  void dispose() {
    _timer?.cancel();
    _pages.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final size = MediaQuery.sizeOf(context);
    final top = MediaQuery.paddingOf(context).top;
    final active = widget.featured.isEmpty ? null : widget.featured[_index];
    final member = AppScope.of(context).signedIn;
    final name = AppScope.of(context).user?.displayName.split(' ').first;
    // At least ~70% of the screen; taller when large text needs the room, so the copy never slides under the top bar.
    // The copy lies over the pages, so the whole hero takes the drag and hands it to them.
    return GestureDetector(
      behavior: HitTestBehavior.translucent,
      onHorizontalDragStart: _count < 2
          ? null
          : (d) {
              _takeOver();
              _drag = _pages.position.drag(d, () => _drag = null);
            },
      onHorizontalDragUpdate: _count < 2 ? null : (d) => _drag?.update(d),
      onHorizontalDragEnd: _count < 2 ? null : (d) => _drag?.end(d),
      onHorizontalDragCancel: () => _drag?.cancel(),
      child: ConstrainedBox(
        constraints: BoxConstraints(minHeight: (size.height * 0.7).clamp(500.0, 640.0)),
        child: Stack(
          alignment: AlignmentDirectional.bottomStart,
          children: [
            Positioned.fill(
              child: _count == 0
                  ? const Artwork(null)
                  : ExcludeSemantics(
                      // Whichever recognizer wins the drag (the pages' own or the one above), a finger stops the autoplay.
                      child: NotificationListener<ScrollStartNotification>(
                        onNotification: (n) {
                          if (n.dragDetails != null) _takeOver();
                          return false;
                        },
                        child: PageView.builder(
                          controller: _pages,
                          itemCount: _count == 1 ? _start + 1 : null,
                          onPageChanged: (p) => setState(() => _page = p),
                          itemBuilder: (_, p) =>
                              Artwork(widget.featured[(p - _start) % _count].media.backdropUrl, alignment: const Alignment(0.2, -0.44)),
                        ),
                      ),
                    ),
            ),
            const Positioned.fill(child: Scrim(stops: [0, 0.5, 1], strength: 1)),
            const Positioned.fill(
              child: Scrim(from: Alignment.topCenter, to: Alignment.bottomCenter, stops: [0, 0.22, 0.4], strength: 0.75),
            ),
            const Positioned.fill(
              child: Scrim(from: Alignment.centerLeft, to: Alignment.centerRight, stops: [0, 0.5, 1], strength: 0.55),
            ),
            // Dark theme dissolves into the canvas; light theme keeps the hero a crisp dark band (a fade to the pale
            // canvas would wash out the caption and pager, as on the web).
            if (context.cm.isDark)
              Positioned(
                left: 0,
                right: 0,
                bottom: 0,
                height: 48,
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
            // Top bar: wordmark, search, profile.
            Positioned(
              top: top + 6,
              left: Space.gutter,
              right: 8,
              child: Row(
                children: [
                  Expanded(
                    child: Semantics(
                      header: true,
                      child: Text(
                        'CineMatch',
                        textScaler: TextScaler.noScaling,
                        style: CmType.display(22, color: Cm.mediaFg),
                        maxLines: 1,
                      ),
                    ),
                  ),
                  if (AppScope.of(context).signedIn) ...[const NotificationBell(), const SizedBox(width: 6)],
                  GlassIconButton(icon: AppIcons.search, label: 'Ara', onTap: () => context.go('/discover/search')),
                ],
              ),
            ),
            Padding(
              padding: EdgeInsets.fromLTRB(Space.gutter, top + 72, Space.gutter, 24),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  EditorialHeader(
                    eyebrow: !member
                        ? 'Bu gece ne izlesem'
                        : name == null
                        ? 'Bu gece sana özel'
                        : 'Bu gece sana özel, $name',
                    title: 'Farklı dünyalara',
                    accent: 'hazır mısın?',
                    accentOnNewLine: true,
                    size: 34,
                    onArtwork: true,
                    lead: member
                        ? 'Zevkine göre seçilmiş yapımlarla yeni hikâyeler seni bekliyor.'
                        : 'Üç kısa seçimle bu akşamın filmini bulalım; hesap gerekmez.',
                  ),
                  const SizedBox(height: 22),
                  Align(
                    alignment: Alignment.centerLeft,
                    child: CmButton(
                      label: 'Bana bir şey seç',
                      icon: AppIcons.play,
                      size: ButtonSize.lg,
                      onPressed: () => context.push('/tonight'),
                    ),
                  ),
                  if (active != null) ...[
                    const SizedBox(height: 18),
                    _Caption(
                      item: active,
                      count: widget.featured.length,
                      index: _index,
                      onPick: (i) {
                        _takeOver();
                        _goTo(_page + i - _index);
                      },
                    ),
                  ],
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _Caption extends StatelessWidget {
  const _Caption({required this.item, required this.count, required this.index, required this.onPick});
  final Recommended item;
  final int count;
  final int index;
  final ValueChanged<int> onPick;

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Expanded(
          child: Pressable(
            onTap: () => openMedia(context, item.media.id),
            semanticLabel: 'Öne çıkan: ${item.media.title}, ${formatMatch(item.match.percent)}',
            excludeChildSemantics: true,
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: 8),
              child: Row(
                children: [
                  Flexible(
                    child: Text(
                      item.media.title,
                      style: CmType.label(Cm.mediaMuted, size: 13.5),
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                  const SizedBox(width: 4),
                  Icon(AppIcons.disclosure, size: 15, color: Cm.mediaMuted),
                ],
              ),
            ),
          ),
        ),
        const SizedBox(width: 12),
        // Indicator bars; each is a button with a 44px target.
        for (var i = 0; i < count; i++)
          Pressable(
            onTap: () => onPick(i),
            semanticLabel: 'Öne çıkan ${i + 1} / $count',
            selected: i == index,
            excludeChildSemantics: true,
            child: SizedBox(
              width: i == index ? 30 : 18,
              height: 44,
              child: Center(
                child: AnimatedContainer(
                  duration: Motion.of(context, Motion.slow),
                  height: 3,
                  margin: const EdgeInsets.symmetric(horizontal: 2),
                  decoration: BoxDecoration(
                    color: i == index ? Cm.mediaFg : Cm.mediaFg.withValues(alpha: 0.3),
                    borderRadius: BorderRadius.circular(2),
                  ),
                ),
              ),
            ),
          ),
      ],
    );
  }
}

class _MoodRow extends StatelessWidget {
  const _MoodRow();

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Padding(
      padding: const EdgeInsets.only(top: 6),
      child: SizedBox(
        height: 44,
        child: ListView(
          scrollDirection: Axis.horizontal,
          padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
          children: [
            Center(child: Text('Ruh haline göre', style: CmType.label(c.fgMuted, size: 13.5))),
            const SizedBox(width: 12),
            for (final mood in Mood.values) ...[
              PillChip(label: mood.label, onTap: () => context.push('/tonight?mood=${mood.name}')),
              const SizedBox(width: 8),
            ],
          ],
        ),
      ),
    );
  }
}

class _HomeSkeleton extends StatelessWidget {
  const _HomeSkeleton();

  @override
  Widget build(BuildContext context) {
    final size = MediaQuery.sizeOf(context);
    return ListView(
      physics: const NeverScrollableScrollPhysics(),
      padding: EdgeInsets.zero,
      children: [
        Skeleton(height: (size.height * 0.7).clamp(500.0, 640.0), radius: 0),
        const SizedBox(height: 32),
        const Padding(
          padding: EdgeInsets.symmetric(horizontal: Space.gutter),
          child: Skeleton(height: 22, width: 200, radius: 6),
        ),
        const SizedBox(height: 16),
        Padding(
          padding: const EdgeInsets.only(left: Space.gutter),
          child: Row(
            children: [
              Skeleton(width: size.width * 0.78, height: size.width * 0.78 / 1.18),
              const SizedBox(width: Space.cardGap),
              Expanded(child: Skeleton(height: size.width * 0.78 / 1.18)),
            ],
          ),
        ),
      ],
    );
  }
}

/// Genre shelves below the personal sections: one row per catalogue genre (GET /catalog/facets), each filled with
/// the first page of that genre ranked by the member's match (GET /catalog?genre=…&sort=match). Rows are built — and
/// so loaded — only as they come near the screen; a genre without titles shows no row.
class _GenreShelves extends StatefulWidget {
  const _GenreShelves({required this.revision});
  final int revision;

  @override
  State<_GenreShelves> createState() => _GenreShelvesState();
}

class _GenreShelvesState extends State<_GenreShelves> {
  late Future<List<GenreFacet>> _facets = AppScope.read(context).api.genreFacets();

  @override
  void didUpdateWidget(covariant _GenreShelves old) {
    super.didUpdateWidget(old);
    if (old.revision != widget.revision) _facets = AppScope.read(context).api.genreFacets();
  }

  @override
  Widget build(BuildContext context) => FutureBuilder(
    future: _facets,
    builder: (context, snap) {
      final genres = [
        for (final f in snap.data ?? const <GenreFacet>[])
          if (f.count > 0) f,
      ];
      // Secondary content: while loading or after an error the personal sections above simply end here.
      if (genres.isEmpty) return const SliverToBoxAdapter(child: SizedBox.shrink());
      return SliverMainAxisGroup(
        slivers: [
          const SliverToBoxAdapter(child: SizedBox(height: Space.section)),
          const SliverToBoxAdapter(child: SectionHeader('Türlere göz at')),
          SliverList.builder(
            itemCount: genres.length,
            itemBuilder: (context, i) => _GenreRow(key: ValueKey(genres[i].genre), facet: genres[i], revision: widget.revision),
          ),
        ],
      );
    },
  );
}

class _GenreRow extends StatefulWidget {
  const _GenreRow({super.key, required this.facet, required this.revision});
  final GenreFacet facet;
  final int revision;

  @override
  State<_GenreRow> createState() => _GenreRowState();
}

class _GenreRowState extends State<_GenreRow> with AutomaticKeepAliveClientMixin {
  static const _pageSize = 12;
  late Future<(List<Recommended>, bool)> _items = _load();

  // A loaded row stays loaded while it scrolls out of view and back.
  @override
  bool get wantKeepAlive => true;

  /// The row's titles and whether the answer is really ranked by the member's match (the API says so).
  Future<(List<Recommended>, bool)> _load() async {
    final page = await AppScope.read(context).api.catalog(
      CatalogQuery(genres: {widget.facet.genre}, sort: CatalogSort.match),
      pageSize: _pageSize,
    );
    final seen = <String>{};
    return (
      [
        for (final r in page.items)
          if (seen.add(r.media.id)) r,
      ],
      page.personalized,
    );
  }

  @override
  void didUpdateWidget(covariant _GenreRow old) {
    super.didUpdateWidget(old);
    if (old.revision != widget.revision) _items = _load();
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    final width = rowCardWidth(context, 128);
    final genre = widget.facet.genre;
    return FutureBuilder(
      future: _items,
      builder: (context, snap) {
        final items = snap.data?.$1;
        final personal = snap.data?.$2 ?? false;
        if (snap.hasError || (items != null && items.isEmpty)) return const SizedBox.shrink();
        return Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            const SizedBox(height: 28),
            SectionHeader(
              genre,
              subtitle: personal ? '${widget.facet.count} yapım · Sana uygunluğa göre sıralı' : '${widget.facet.count} yapım',
              onMore: () => context.go(Uri(path: '/discover', queryParameters: {'genre': genre, if (personal) 'sort': 'match'}).toString()),
            ),
            const SizedBox(height: Space.headerGap),
            if (items == null)
              // Same height as the loaded row, so nothing below jumps when it arrives.
              SizedBox(height: posterRowHeight(context, width))
            else
              ScrollRow(
                height: posterRowHeight(context, width),
                itemCount: items.length,
                itemBuilder: (_, i) => SizedBox(
                  width: width,
                  child: PosterCard(media: items[i].media, matchPercent: items[i].match.percent),
                ),
              ),
          ],
        );
      },
    );
  }
}

/// One quiet invitation on a guest's Home: what an account adds, said once, between the shelves.
class _GuestInvite extends StatelessWidget {
  const _GuestInvite();

  static final _steps = [
    (AppIcons.swipe, 'Kaydır', 'Sağa beğendim, sola beğenmedim, yukarı izledim.'),
    (() => AppIcons.taste, 'Seni tanısın', 'Beğendiklerini seven insanların neler sevdiğine bakar.'),
    (() => AppIcons.watchlist, 'Bu akşam hazır', 'Ne izleyeceğin, neden sana uyduğuyla birlikte önünde.'),
  ];

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Gutter(
      child: Container(
        padding: const EdgeInsets.all(20),
        decoration: BoxDecoration(
          color: c.surface,
          borderRadius: BorderRadius.circular(Radii.card),
          border: Border.all(color: c.lineStrong),
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Semantics(
              header: true,
              child: Text('10 film kaydır, seni tanısın.', style: CmType.display(22, color: c.fg)),
            ),
            const SizedBox(height: 6),
            Text('Sonra ne izleyeceğini sen aramazsın.', style: CmType.body(c.fgMuted, size: 15)),
            const SizedBox(height: 18),
            for (final (i, (icon, title, body)) in _steps.indexed)
              Padding(
                padding: const EdgeInsets.only(bottom: 14),
                child: MergeSemantics(
                  child: Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Icon(icon(), size: 22, color: c.fg),
                      const SizedBox(width: 14),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text('${i + 1}. $title', style: CmType.label(c.fg, size: 15, weight: FontWeight.w600)),
                            const SizedBox(height: 2),
                            Text(body, style: CmType.body(c.fgMuted, size: 14)),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),
              ),
            const SizedBox(height: 4),
            CmButton(label: 'Kaydırmaya başla', expand: true, onPressed: () => context.push('/register')),
            const SizedBox(height: 4),
            CmButton(label: 'Zaten hesabım var', variant: ButtonVariant.ghost, expand: true, onPressed: () => context.push('/login')),
          ],
        ),
      ),
    );
  }
}
