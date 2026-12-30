import 'dart:async';

import 'package:flutter/gestures.dart';
import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../social/activity_widgets.dart';
import '../../core/artwork_store.dart';
import '../../core/still_focus.dart';
import '../../app/app_state.dart';
import '../../app/shell.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/util/format.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/media_cards.dart';
import '../../core/widgets/page.dart';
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
              SliverToBoxAdapter(
                child: OverStill(child: _Hero(feed: feed)),
              ),
              if (app.signedIn && feed.featured.isNotEmpty) ...[
                const SliverToBoxAdapter(child: SizedBox(height: Space.section)),
                SliverToBoxAdapter(child: _Tonight(picks: feed.featured)),
                const SliverToBoxAdapter(child: SizedBox(height: 12)),
              ],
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
    final poster = rowCardWidth(context, 128);
    final trend = rowCardWidth(context, 196);
    final tile = rowCardWidth(context, 220);
    Widget gap([double h = Space.section]) => SliverToBoxAdapter(child: SizedBox(height: h));
    return [
      if (feed.watchlist.isNotEmpty) ...[
        gap(),
        SliverToBoxAdapter(
          child: SectionHeader(
            'Listem',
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
      SliverToBoxAdapter(child: SectionHeader('Bu hafta yükselenler', onMore: () => context.push('/home/trends'))),
      gap(Space.headerGap),
      SliverToBoxAdapter(
        child: ScrollRow(
          height: trend / 1.37,
          itemCount: feed.trending.length,
          itemBuilder: (_, i) => TrendingCard(media: feed.trending[i].media, rank: feed.trending[i].rank, width: trend),
        ),
      ),
      gap(),
      SliverToBoxAdapter(child: SectionHeader('Keşfet', onMore: () => context.go('/discover'))),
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

/// How much of the row of stills shows above the bottom edge of the screen; the rest invites to scroll.
const _peek = 152.0;
const _stillHeight = 190.0;

/// "Bugün öne çıkanlar": the day's most watched films and series, one at a time from edge to edge. Moved by hand only.
class _Hero extends StatefulWidget {
  const _Hero({required this.feed});
  final HomeFeed feed;

  @override
  State<_Hero> createState() => _HeroState();
}

class _HeroState extends State<_Hero> {
  // Starts far from zero so it can be swiped backwards from the first title too.
  static const _start = 10000;
  final _pages = PageController(initialPage: _start);
  late List<MediaSummary> _items = _titles();
  int _page = _start;

  /// The page that shows the first of [_items].
  int _base = _start;
  Drag? _drag;

  /// An API from before the daily row still has tonight's picks to show.
  List<MediaSummary> _titles() => widget.feed.today.isNotEmpty ? widget.feed.today : [for (final p in widget.feed.featured) p.media];

  int get _count => _items.length;
  int get _index => _count == 0 ? 0 : (_page - _base) % _count;
  MediaSummary? get _current => _count == 0 ? null : _items[_index];

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    // The other titles are a swipe away: their pictures are there before the finger is.
    for (final m in _items) {
      if (Still.smallUrl(m) case final url?) {
        unawaited(precacheImage(ArtworkImage(url), context, onError: (_, _) {}));
        unawaited(StillFocus.of(url));
      }
    }
  }

  @override
  void didUpdateWidget(covariant _Hero old) {
    super.didUpdateWidget(old);
    if (identical(old.feed, widget.feed)) return;
    // A reload may drop a title that was just marked as watched; the one on screen stays where it is.
    final shown = _current?.id;
    _items = _titles();
    final at = _items.indexWhere((m) => m.id == shown);
    _base = _page - (at < 0 ? 0 : at);
  }

  void _step(int by) => Motion.reduced(context)
      ? _pages.jumpToPage(_page + by)
      : _pages.animateToPage(_page + by, duration: Motion.slow, curve: Motion.emphasized);

  /// 1 while a title rests, 0 halfway to the next: its words leave with the picture instead of jumping.
  double get _rest {
    if (!_pages.hasClients || !_pages.position.hasContentDimensions) return 1;
    final p = _pages.page!;
    return (1 - 2 * (p - p.round()).abs()).clamp(0.0, 1.0);
  }

  @override
  void dispose() {
    _pages.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final height = MediaQuery.sizeOf(context).height;
    final top = MediaQuery.paddingOf(context).top;
    final active = _current;
    final canvas = context.cm.canvas;
    // The copy lies over the pages, so the whole hero takes the drag and hands it to them.
    return GestureDetector(
      behavior: HitTestBehavior.translucent,
      onHorizontalDragStart: _count < 2 ? null : (d) => _drag = _pages.position.drag(d, () => _drag = null),
      onHorizontalDragUpdate: _count < 2 ? null : (d) => _drag?.update(d),
      onHorizontalDragEnd: _count < 2 ? null : (d) => _drag?.end(d),
      onHorizontalDragCancel: () => _drag?.cancel(),
      child: ConstrainedBox(
        // Taller when large text needs the room, so the copy never slides under the top bar.
        constraints: BoxConstraints(minHeight: height + _stillHeight - _peek),
        child: Stack(
          alignment: AlignmentDirectional.bottomStart,
          children: [
            Positioned.fill(
              child: _count == 0
                  ? const Artwork(null)
                  : ExcludeSemantics(
                      child: PageView.builder(
                        controller: _pages,
                        itemCount: _count == 1 ? _start + 1 : null,
                        onPageChanged: (p) => setState(() => _page = p),
                        itemBuilder: (_, p) => Still(_items[(p - _base) % _count]),
                      ),
                    ),
            ),
            const Positioned.fill(
              child: IgnorePointer(
                child: DecoratedBox(
                  decoration: BoxDecoration(
                    gradient: LinearGradient(
                      begin: Alignment.topCenter,
                      end: Alignment.bottomCenter,
                      stops: [0, 0.18, 0.4, 0.72, 1],
                      colors: [Color(0x66000000), Color(0x00000000), Color(0x00000000), Color(0xC7000000), Color(0xEB000000)],
                    ),
                  ),
                ),
              ),
            ),
            // The picture dissolves into the page below.
            Positioned(
              left: 0,
              right: 0,
              bottom: 0,
              height: 70,
              child: IgnorePointer(
                child: DecoratedBox(
                  decoration: BoxDecoration(
                    gradient: LinearGradient(
                      begin: Alignment.bottomCenter,
                      end: Alignment.topCenter,
                      colors: [canvas, canvas.withValues(alpha: 0)],
                    ),
                  ),
                ),
              ),
            ),
            Positioned(
              top: top + 4,
              left: Space.gutter,
              right: 12,
              child: Row(
                children: [
                  Expanded(
                    child: Semantics(
                      header: true,
                      child: Text(
                        'CineMatch',
                        textScaler: TextScaler.noScaling,
                        style: CmType.display(23, color: Cm.mediaFg).copyWith(shadows: _soft),
                        maxLines: 1,
                      ),
                    ),
                  ),
                  if (AppScope.of(context).signedIn) const NotificationBell(),
                ],
              ),
            ),
            Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                SizedBox(height: top + 72),
                if (active != null)
                  Padding(
                    padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
                    child: AnimatedBuilder(
                      animation: _pages,
                      builder: (context, child) => Opacity(opacity: _rest, child: child),
                      child: _Highlight(media: active, listed: widget.feed.listed.contains(active.id)),
                    ),
                  ),
                if (_count > 1) ...[const SizedBox(height: 20), _Dots(count: _count, index: _index, title: active!.title, onStep: _step)],
                const SizedBox(height: 22),
                _StillRow(items: widget.feed.recommendations),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

const _soft = [Shadow(color: Color(0x59000000), blurRadius: 12)];

/// Why tonight's title is here, in one line.
String tonightReason(HomePick pick, {required bool member}) => switch (pick.source) {
  HomePickSource.watchlist => 'Listende seni bekliyor',
  HomePickSource.taste => 'Bana göre dediklerinden, daha izlemedin',
  HomePickSource.recommendation when member && pick.match.reason != null => reasonText(pick.match.reason!, MatchConfidence.high),
  HomePickSource.recommendation => pick.media.genres.take(2).join(', '),
};

/// Puts [media] on the list from Home, with a way back.
Future<void> _addToList(BuildContext context, MediaSummary media) async {
  final app = AppScope.read(context);
  try {
    await app.interact(media.id, InteractionAction.watchlistAdd, source: InteractionSource.home);
    if (context.mounted) {
      showMessage(
        context,
        '${media.title} listene eklendi.',
        onAction: () => app.interact(media.id, InteractionAction.watchlistRemove, source: InteractionSource.home),
      );
    }
  } catch (e) {
    if (context.mounted) showError(context, e);
  }
}

/// The words over the hero's picture.
class _Highlight extends StatelessWidget {
  const _Highlight({required this.media, required this.listed});
  final MediaSummary media;

  /// What the feed knew; the app's own state is newer once there is one.
  final bool listed;

  @override
  Widget build(BuildContext context) {
    final m = media;
    final app = AppScope.of(context);
    final listed = app.knows(m.id) ? app.stateOf(m.id).inWatchlist : this.listed;
    final style = CmType.display(heroSize(m.title), color: Cm.mediaFg).copyWith(shadows: _soft);
    final facts = [m.type == MediaType.tvShow ? 'Dizi' : 'Film', if (m.year != null) '${m.year}', m.genres.take(2).join(', ')];
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          'Bugün öne çıkanlar',
          style: CmType.label(Cm.mediaFg, size: 17, weight: FontWeight.w600).copyWith(shadows: _soft),
        ),
        const SizedBox(height: 6),
        Semantics(
          header: true,
          child: DisplayHeading(m.title, style: style, maxLines: 3, overflow: TextOverflow.ellipsis),
        ),
        const SizedBox(height: 10),
        Text(
          facts.where((f) => f.isNotEmpty).join(' · '),
          style: CmType.label(Cm.mediaMuted, size: 16).copyWith(shadows: _soft),
          maxLines: 2,
          overflow: TextOverflow.ellipsis,
        ),
        const SizedBox(height: 22),
        Row(
          children: [
            Expanded(
              child: CmButton(
                label: listed ? 'Nerede izlenir?' : 'Listeme ekle',
                icon: listed ? null : AppIcons.add,
                semanticLabel: listed ? '${m.title}: nerede izlenir?' : '${m.title}: listeme ekle',
                variant: ButtonVariant.onArtwork,
                size: ButtonSize.lg,
                expand: true,
                onPressed: listed ? () => openMedia(context, m.id) : () => _addToList(context, m),
              ),
            ),
            const SizedBox(width: 10),
            GlassIconButton(icon: AppIcons.disclosure, label: '${m.title} sayfasını aç', size: 52, onTap: () => openMedia(context, m.id)),
          ],
        ),
      ],
    );
  }
}

/// Where the hero is among today's titles; screen readers step through them here.
class _Dots extends StatelessWidget {
  const _Dots({required this.count, required this.index, required this.title, required this.onStep});
  final int count;
  final int index;
  final String title;
  final ValueChanged<int> onStep;

  @override
  Widget build(BuildContext context) => Semantics(
    container: true,
    label: 'Bugün öne çıkanlar',
    value: '$title, ${index + 1} / $count',
    increasedValue: '${(index + 1) % count + 1} / $count',
    decreasedValue: '${(index - 1) % count + 1} / $count',
    onIncrease: () => onStep(1),
    onDecrease: () => onStep(-1),
    child: Row(
      mainAxisAlignment: MainAxisAlignment.center,
      children: [
        for (var i = 0; i < count; i++)
          AnimatedContainer(
            duration: Motion.of(context, Motion.base),
            curve: Motion.standard,
            margin: const EdgeInsets.symmetric(horizontal: 3.5),
            width: i == index ? 20 : 7,
            height: 7,
            decoration: BoxDecoration(
              color: Cm.white.withValues(alpha: i == index ? 1 : 0.4),
              borderRadius: BorderRadius.circular(4),
            ),
          ),
      ],
    ),
  );
}

/// "Bu akşam senin filmin": one answer for this member. It comes from their own list first, then from what they called
/// "bana göre", then from the engine (the API's order); shuffling shows the next one.
class _Tonight extends StatefulWidget {
  const _Tonight({required this.picks});
  final List<HomePick> picks;

  @override
  State<_Tonight> createState() => _TonightState();
}

class _TonightState extends State<_Tonight> {
  late HomePick _pick = widget.picks.first;

  @override
  void didUpdateWidget(covariant _Tonight old) {
    super.didUpdateWidget(old);
    // A reload (after "Bunu izleyeceğim", say) reorders the picks; the title on screen stays.
    _pick = widget.picks.where((p) => p.media.id == _pick.media.id).firstOrNull ?? _pick;
  }

  void _shuffle() {
    final at = widget.picks.indexWhere((p) => p.media.id == _pick.media.id);
    setState(() => _pick = widget.picks[(at + 1) % widget.picks.length]);
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final m = _pick.media;
    final listed = app.knows(m.id) ? app.stateOf(m.id).inWatchlist : _pick.source == HomePickSource.watchlist;
    final reason = tonightReason(_pick, member: app.signedIn);
    return Gutter(
      child: ClipRRect(
        borderRadius: BorderRadius.circular(Radii.sheet),
        child: ConstrainedBox(
          constraints: BoxConstraints(minHeight: MediaQuery.sizeOf(context).width * 1.02),
          child: Stack(
            alignment: Alignment.bottomLeft,
            children: [
              Positioned.fill(
                child: AnimatedSwitcher(
                  duration: Motion.of(context, Motion.slow),
                  child: SizedBox.expand(key: ValueKey(m.id), child: Still(m)),
                ),
              ),
              const Positioned.fill(child: Scrim(stops: [0, 0.4, 0.85])),
              Padding(
                padding: const EdgeInsets.fromLTRB(20, 120, 20, 20),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      m.type == MediaType.tvShow ? 'Bu akşam senin dizin' : 'Bu akşam senin filmin',
                      style: CmType.label(Cm.mediaFg, size: 16, weight: FontWeight.w600).copyWith(shadows: _soft),
                    ),
                    const SizedBox(height: 4),
                    Semantics(
                      header: true,
                      child: Text(
                        m.title,
                        style: CmType.display(heroSize(m.title, max: 36), color: Cm.mediaFg).copyWith(shadows: _soft),
                        maxLines: 3,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ),
                    if (reason.isNotEmpty) ...[
                      const SizedBox(height: 8),
                      Text(
                        reason,
                        style: CmType.label(Cm.mediaMuted, size: 15).copyWith(shadows: _soft),
                        maxLines: 3,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ],
                    const SizedBox(height: 18),
                    Row(
                      children: [
                        Expanded(
                          child: CmButton(
                            label: listed ? 'Nerede izlenir?' : 'Bunu izleyeceğim',
                            semanticLabel: listed ? '${m.title}: nerede izlenir?' : '${m.title}: bunu izleyeceğim, listeme ekle',
                            variant: ButtonVariant.onArtwork,
                            size: ButtonSize.lg,
                            expand: true,
                            onPressed: listed ? () => openMedia(context, m.id) : () => _addToList(context, m),
                          ),
                        ),
                        if (widget.picks.length > 1) ...[
                          const SizedBox(width: 10),
                          GlassIconButton(icon: AppIcons.shuffle, label: 'Başka bir öneri göster', size: 52, onTap: _shuffle),
                        ],
                      ],
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

/// More stills running under the bar: today's recommendations, then the way to all of them.
class _StillRow extends StatelessWidget {
  const _StillRow({required this.items});
  final List<Recommended> items;

  @override
  Widget build(BuildContext context) {
    final member = AppScope.of(context).signedIn;
    final width = rowCardWidth(context, 170);
    return Semantics(
      container: true,
      explicitChildNodes: true,
      label: member ? 'Sana özel öneriler' : 'Çok sevilenler',
      child: ScrollRow(
        height: _stillHeight,
        gap: 10,
        itemCount: items.isEmpty ? 0 : items.length + 1,
        itemBuilder: (context, i) => i < items.length
            ? StillCard(media: items[i].media, percent: items[i].match.percent, width: width)
            : Center(
                child: CmButton(
                  label: 'Hepsini gör',
                  variant: ButtonVariant.media,
                  onPressed: () => context.go(member ? '/discover?sort=match' : '/discover?browse=all'),
                ),
              ),
      ),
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
        Skeleton(height: size.height - _peek, radius: 0),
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
    (AppIcons.swipe, 'Kaydır', 'Sağa bana göre, sola bana göre değil, yukarı sonra izle.'),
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
          color: c.panel,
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
