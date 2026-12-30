import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/media_cards.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import 'filters_sheet.dart';
import '../../core/theme/app_icons.dart';

/// Shortcut presets (Home's discover tiles land here too): the API's own presets where it has one
/// (GET /catalog?collection=…), otherwise a plain filter. A server preset carries the sort the server would apply
/// itself (CatalogPresets), so the sort button says what the list really is and a different choice is sent explicitly.
CatalogQuery presetQuery(String? key) => switch (key) {
  'top-rated' || 'hidden-gems' => CatalogQuery(collection: key, sort: CatalogSort.rating),
  'new' => const CatalogQuery(collection: 'new', sort: CatalogSort.newest),
  'runtime' => const CatalogQuery(maxRuntime: 100),
  'genres' => const CatalogQuery(sort: CatalogSort.rating),
  _ => const CatalogQuery(),
};

/// "Canın ne çekiyor?": feelings instead of categories, each one a plain any-of genre filter on the catalogue.
class Feeling {
  const Feeling(this.key, this.name, this.query);
  final String key;
  final String name;
  final CatalogQuery query;
}

const feelings = [
  Feeling('tuhaf', 'Tuhaf', CatalogQuery(collection: 'hidden-gems', sort: CatalogSort.rating, genres: {'Gizem', 'Fantastik'})),
  Feeling('nefes-kesen', 'Nefes kesen', CatalogQuery(genres: {'Gerilim', 'Aksiyon'})),
  Feeling('asik-eden', 'Âşık eden', CatalogQuery(genres: {'Romantik'})),
  Feeling('kaybolmalik', 'Kaybolmalık', CatalogQuery(genres: {'Bilim Kurgu', 'Fantastik', 'Macera'})),
  Feeling('karanlik', 'Karanlık', CatalogQuery(genres: {'Suç', 'Korku', 'Gizem'})),
];

final _shortcuts = [
  ('top-rated', 'Yüksek puanlılar', AppIcons.topRated),
  ('new', 'Yeni çıkanlar', AppIcons.fresh),
  ('runtime', 'Kısa ve öz', AppIcons.clock),
  ('hidden-gems', 'Gizli cevherler', AppIcons.gem),
];

/// Keşfet: without parameters the feelings, with any (`feel`, `genre`, `preset`, `browse=all`, …) the catalogue.
class DiscoverScreen extends StatelessWidget {
  const DiscoverScreen({super.key, this.params = const {}});
  final Map<String, String> params;

  @override
  Widget build(BuildContext context) => params.isEmpty ? const _Feelings() : _Catalogue(params: params);
}

class _Feelings extends StatelessWidget {
  const _Feelings();

  /// One still per feeling, no title twice.
  Future<List<MediaSummary?>> _stills(BuildContext context) async {
    final api = AppScope.read(context).api;
    final pages = await Future.wait([for (final f in feelings) api.catalog(f.query)]);
    final used = <String>{};
    return [
      for (final page in pages) page.items.map((r) => r.media).where((m) => m.backdropUrl != null).where((m) => used.add(m.id)).firstOrNull,
    ];
  }

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final top = MediaQuery.paddingOf(context).top;
    return Scaffold(
      body: Loader<List<MediaSummary?>>(
        load: () => _stills(context),
        loading: _body(context, null),
        builder: (context, stills, _) => Stack(
          children: [
            Positioned.fill(child: Ambient(stills.first?.backdropSmallUrl)),
            _body(context, stills),
            // Keeps the clock readable while the bands scroll under it.
            Positioned(
              left: 0,
              right: 0,
              top: 0,
              height: top,
              child: IgnorePointer(
                child: DecoratedBox(
                  decoration: BoxDecoration(
                    gradient: LinearGradient(
                      begin: Alignment.topCenter,
                      end: Alignment.bottomCenter,
                      colors: [c.canvas.withValues(alpha: 0.55), c.canvas.withValues(alpha: 0)],
                    ),
                  ),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _body(BuildContext context, List<MediaSummary?>? stills) {
    final c = context.cm;
    return ListView(
      padding: EdgeInsets.only(top: MediaQuery.paddingOf(context).top + 18, bottom: bottomClearance(context, 28)),
      children: [
        Gutter(
          bottom: 20,
          child: Semantics(
            header: true,
            child: DisplayHeading('Canın ne çekiyor?', style: CmType.display(43, color: c.fg)),
          ),
        ),
        for (final (i, f) in feelings.indexed) _Band(name: f.name, still: stills?[i], onTap: () => context.go('/discover?feel=${f.key}')),
        Padding(
          padding: const EdgeInsets.fromLTRB(Space.gutter, 26, Space.gutter, 0),
          child: Wrap(
            spacing: 8,
            runSpacing: 10,
            children: [
              PillChip(label: 'Bu hafta yükselenler', icon: AppIcons.trending, onTap: () => context.push('/discover/trends')),
              for (final (key, label, icon) in _shortcuts)
                PillChip(label: label, icon: icon, onTap: () => context.go('/discover?preset=$key')),
              PillChip(label: 'Tüm katalog', icon: AppIcons.filters, onTap: () => context.go('/discover?browse=all')),
            ],
          ),
        ),
      ],
    );
  }
}

/// One feeling: a strip of film from edge to edge.
class _Band extends StatelessWidget {
  const _Band({required this.name, required this.still, required this.onTap});
  final String name;
  final MediaSummary? still;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Pressable(
    onTap: onTap,
    semanticLabel: '$name yapımlar',
    excludeChildSemantics: true,
    borderRadius: BorderRadius.zero,
    child: ConstrainedBox(
      constraints: const BoxConstraints(minHeight: 132),
      child: Stack(
        alignment: AlignmentDirectional.centerStart,
        children: [
          Positioned.fill(child: Artwork(still?.backdropUrl, cacheWidth: 1200, alignment: const Alignment(0, -0.35))),
          const Positioned.fill(
            child: Scrim(from: Alignment.centerLeft, to: Alignment.centerRight, stops: [0, 0.5, 1], strength: 0.75),
          ),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: Space.gutter, vertical: 20),
            child: DisplayHeading(name, style: CmType.display(38, color: Cm.mediaFg)),
          ),
        ],
      ),
    ),
  );
}

class _Catalogue extends StatefulWidget {
  const _Catalogue({required this.params});
  final Map<String, String> params;

  @override
  State<_Catalogue> createState() => _CatalogueState();
}

class _CatalogueState extends State<_Catalogue> {
  late CatalogQuery _query;

  /// Pages after the first ("Daha fazla göster"), for the first page they continue ([_base]).
  CatalogPage? _base;
  final List<Recommended> _more = [];
  CatalogPage? _last;
  bool _loadingMore = false;

  /// Why the last "more" request failed; shown at the end of the list next to its retry, never over it.
  Object? _moreError;

  Future<void> _loadMore(CatalogPage base) async {
    setState(() {
      _loadingMore = true;
      _moreError = null;
    });
    try {
      final next = await AppScope.read(context).api.catalog(_query, page: (_last ?? base).page + 1);
      if (!mounted || !identical(base, _base)) return;
      setState(() {
        // A title already on an earlier page (the list moved between requests) is not shown twice.
        final shown = {
          for (final r in [...base.items, ..._more]) r.media.id,
        };
        _more.addAll(next.items.where((r) => shown.add(r.media.id)));
        _last = next;
      });
    } catch (e) {
      if (mounted && identical(base, _base)) setState(() => _moreError = e);
    } finally {
      if (mounted && identical(base, _base)) setState(() => _loadingMore = false);
    }
  }

  @override
  void initState() {
    super.initState();
    _fromParams();
  }

  @override
  void didUpdateWidget(covariant _Catalogue old) {
    super.didUpdateWidget(old);
    if (old.params.toString() != widget.params.toString()) setState(_fromParams);
  }

  Feeling? get _feeling => feelings.where((f) => f.key == widget.params['feel']).firstOrNull;

  void _fromParams() {
    final p = widget.params;
    var q = _feeling?.query ?? presetQuery(p['preset']);
    if (p['sort'] == 'match') q = q.copyWith(sort: CatalogSort.match);
    if (p['genre'] != null) q = q.copyWith(genres: {p['genre']!});
    if (p['person'] != null) q = q.copyWith(personId: () => p['person'], personName: () => p['personName']);
    _query = q;
  }

  void _set(CatalogQuery q) => setState(() => _query = q);

  /// A shortcut reads as selected while its constraint is part of the query (filters may keep or drop it), so a
  /// preset never stays applied without showing.
  bool _presetOn(String key) => key == 'runtime' ? _query.maxRuntime == 100 && _query.collection == null : _query.collection == key;

  /// Turning a shortcut off removes only what it added; other filters and the type stay.
  CatalogQuery _withoutPreset(String key) =>
      key == 'runtime' ? _query.copyWith(maxRuntime: () => null) : _query.copyWith(collection: () => null, sort: CatalogSort.popularity);

  Future<void> _openFilters(List<String> genres) async {
    final next = await showFilters(context, _query, genres);
    if (next != null) _set(next);
  }

  Future<void> _openSort() async {
    final c = context.cm;
    final next = await showCmSheet<CatalogSort>(
      context,
      title: 'Sırala',
      builder: (sheet) => Column(
        children: [
          for (final s in CatalogSort.values)
            Pressable(
              onTap: () => Navigator.pop(sheet, s),
              semanticLabel: s.label,
              selected: s == _query.sort,
              excludeChildSemantics: true,
              child: Container(
                padding: const EdgeInsets.symmetric(vertical: 15),
                decoration: BoxDecoration(
                  border: Border(bottom: BorderSide(color: c.line)),
                ),
                child: Row(
                  children: [
                    Expanded(
                      child: Text(
                        s.label,
                        style: CmType.label(c.fg, size: 15.5, weight: s == _query.sort ? FontWeight.w600 : FontWeight.w500),
                      ),
                    ),
                    if (s == _query.sort) Icon(AppIcons.check, size: 18, color: c.fg),
                  ],
                ),
              ),
            ),
        ],
      ),
    );
    if (next != null) _set(_query.copyWith(sort: next));
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final c = context.cm;
    final top = MediaQuery.paddingOf(context).top;
    return Scaffold(
      body: Loader<CatalogPage>(
        reloadKey: (
          _query.type,
          _query.genres.join(','),
          _query.yearFrom,
          _query.minRating,
          _query.maxRuntime,
          _query.personId,
          _query.sort,
          _query.collection,
          app.revision,
        ),
        load: () => app.api.catalog(_query),
        loading: const _DiscoverSkeleton(),
        builder: (context, page, reload) {
          if (!identical(page, _base)) {
            // A new first page (other filters, or a reload) starts the list over; a "more" request still on its way
            // for the old list no longer keeps the new list's button busy.
            _base = page;
            _more.clear();
            _last = null;
            _loadingMore = false;
            _moreError = null;
          }
          final items = [...page.items, ..._more];
          final hasMore = (_last ?? page).hasMore;
          final light = page.items.firstOrNull?.media;
          return Stack(
            children: [
              Positioned.fill(child: Ambient(light?.backdropSmallUrl ?? light?.posterSmallUrl)),
              CustomScrollView(
                keyboardDismissBehavior: ScrollViewKeyboardDismissBehavior.onDrag,
                slivers: [
                  SliverPadding(
                    padding: EdgeInsets.fromLTRB(Space.gutter, top + 4, Space.gutter, 0),
                    sliver: SliverToBoxAdapter(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          GlassIconButton(
                            icon: AppIcons.back,
                            label: 'Keşfet’e dön',
                            onArtwork: false,
                            onTap: () => context.go('/discover'),
                          ),
                          const SizedBox(height: 16),
                          Semantics(
                            header: true,
                            child: DisplayHeading(_feeling?.name ?? 'Katalog', style: CmType.display(43, color: c.fg)),
                          ),
                        ],
                      ),
                    ),
                  ),
                  SliverToBoxAdapter(
                    child: Padding(
                      padding: const EdgeInsets.only(top: 16),
                      // A row as tall as its chips (so large text is never cut), scrolling sideways.
                      child: SingleChildScrollView(
                        scrollDirection: Axis.horizontal,
                        padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
                        child: Row(
                          children: [
                            PillChip(label: 'Bu hafta yükselenler', icon: AppIcons.trending, onTap: () => context.push('/discover/trends')),
                            for (final (key, label, icon) in _shortcuts) ...[
                              const SizedBox(width: 8),
                              PillChip(
                                label: label,
                                icon: _presetOn(key) ? null : icon,
                                selected: _presetOn(key),
                                onTap: () =>
                                    _set(_presetOn(key) ? _withoutPreset(key) : presetQuery(key).copyWith(type: () => _query.type)),
                              ),
                            ],
                          ],
                        ),
                      ),
                    ),
                  ),
                  SliverPadding(
                    padding: const EdgeInsets.fromLTRB(Space.gutter, 14, Space.gutter, 0),
                    sliver: SliverToBoxAdapter(
                      child: Wrap(
                        spacing: 8,
                        runSpacing: 10,
                        crossAxisAlignment: WrapCrossAlignment.center,
                        children: [
                          SegmentedControl<MediaType?>(
                            label: 'İçerik türü',
                            options: const [(null, 'Tümü'), (MediaType.movie, 'Film'), (MediaType.tvShow, 'Dizi')],
                            value: _query.type,
                            onChanged: (t) => _set(_query.copyWith(type: () => t)),
                          ),
                          PillChip(
                            label: _query.activeFilterCount == 0 ? 'Filtreler' : 'Filtreler · ${_query.activeFilterCount}',
                            icon: AppIcons.filters,
                            selected: false,
                            onTap: () => _openFilters(page.facetsGenres),
                          ),
                          PillChip(
                            label: _query.sort.label,
                            semanticLabel: 'Sıralama: ${_query.sort.label}',
                            trailing: Icon(AppIcons.expand, size: 15, color: c.fgMuted),
                            onTap: _openSort,
                          ),
                        ],
                      ),
                    ),
                  ),
                  SliverToBoxAdapter(
                    child: _ActiveFilters(
                      query: _query,
                      // The page's own title already says what the feeling's genres are.
                      genres: _feeling == null || _query.genres.join() != _feeling!.query.genres.join(),
                      onChange: (q) => _set(q),
                    ),
                  ),
                  SliverPadding(
                    padding: const EdgeInsets.fromLTRB(Space.gutter, 14, Space.gutter, 14),
                    sliver: SliverToBoxAdapter(
                      // While other filters load, the previous results stay (dimmed) and the line says so, also to VoiceOver.
                      child: Semantics(
                        liveRegion: true,
                        child: Text(
                          LoaderRefreshing.of(context) ? 'Yükleniyor…' : '${page.totalCount} yapım',
                          style: CmType.meta(c.fgMuted, size: 14),
                        ),
                      ),
                    ),
                  ),
                  if (page.items.isEmpty)
                    SliverToBoxAdapter(
                      child: EmptyState(
                        icon: AppIcons.noResults,
                        title: 'Bu filtrelerle eşleşen yapım yok',
                        body: 'Bir filtreyi kaldırmayı ya da türü değiştirmeyi dene.',
                        action: CmButton(
                          label: 'Filtreleri temizle',
                          variant: ButtonVariant.outline,
                          onPressed: () => _set(const CatalogQuery()),
                        ),
                      ),
                    )
                  else
                    SliverAnimatedOpacity(
                      opacity: LoaderRefreshing.of(context) ? 0.5 : 1,
                      duration: Motion.of(context, Motion.fast),
                      sliver: SliverPadding(
                        padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
                        sliver: SliverGrid.builder(
                          gridDelegate: SliverGridDelegateWithFixedCrossAxisCount(
                            crossAxisCount: MediaQuery.sizeOf(context).width >= 600 ? 4 : 2,
                            mainAxisSpacing: 22,
                            crossAxisSpacing: 14,
                            // Poster 2:3 plus two text lines; grows with the text scale so titles never clip.
                            mainAxisExtent:
                                (MediaQuery.sizeOf(context).width - Space.gutter * 2 - 14) / 2 * 1.5 +
                                10 +
                                MediaQuery.textScalerOf(context).scale(64),
                          ),
                          itemCount: items.length,
                          itemBuilder: (_, i) => PosterCard(media: items[i].media, matchPercent: items[i].match.percent),
                        ),
                      ),
                    ),
                  if (hasMore)
                    SliverPadding(
                      padding: const EdgeInsets.fromLTRB(Space.gutter, 22, Space.gutter, 0),
                      sliver: SliverToBoxAdapter(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.stretch,
                          children: [
                            if (_moreError != null) ...[
                              Semantics(
                                liveRegion: true,
                                child: Text(errorMessage(_moreError!), style: CmType.meta(c.fgMuted), textAlign: TextAlign.center),
                              ),
                              const SizedBox(height: 8),
                            ],
                            CmButton(
                              label: _moreError == null ? 'Daha fazla göster' : 'Tekrar dene',
                              variant: ButtonVariant.outline,
                              expand: true,
                              busy: _loadingMore,
                              onPressed: () => _loadMore(page),
                            ),
                          ],
                        ),
                      ),
                    ),
                  SliverToBoxAdapter(child: SizedBox(height: bottomClearance(context, 32))),
                ],
              ),
            ],
          );
        },
      ),
    );
  }
}

class _ActiveFilters extends StatelessWidget {
  const _ActiveFilters({required this.query, required this.genres, required this.onChange});
  final CatalogQuery query;
  final bool genres;
  final ValueChanged<CatalogQuery> onChange;

  @override
  Widget build(BuildContext context) {
    final chips = <(String, CatalogQuery)>[
      if (query.personName != null) ('Kişi: ${query.personName}', query.copyWith(personId: () => null, personName: () => null)),
      if (genres)
        for (final g in query.genres) (g, query.copyWith(genres: {...query.genres}..remove(g))),
      if (query.yearFrom != null) ('${query.yearFrom}+', query.copyWith(yearFrom: () => null)),
      if (query.minRating != null)
        ('${query.minRating!.toStringAsFixed(query.minRating! % 1 == 0 ? 0 : 1)}+ puan', query.copyWith(minRating: () => null)),
      if (query.maxRuntime != null) ('≤ ${query.maxRuntime} dk', query.copyWith(maxRuntime: () => null)),
    ];
    if (chips.isEmpty) return const SizedBox.shrink();
    return Padding(
      padding: const EdgeInsets.fromLTRB(Space.gutter, 12, Space.gutter, 0),
      child: Wrap(
        spacing: 8,
        runSpacing: 8,
        children: [
          for (final (label, next) in chips)
            Semantics(
              button: true,
              label: '$label filtresini kaldır',
              excludeSemantics: true,
              child: PillChip(label: label, selected: true, icon: AppIcons.remove, onTap: () => onChange(next)),
            ),
        ],
      ),
    );
  }
}

/// First load: the page's own geometry (header, controls, poster grid) instead of a lone spinner.
class _DiscoverSkeleton extends StatelessWidget {
  const _DiscoverSkeleton();

  @override
  Widget build(BuildContext context) {
    final top = MediaQuery.paddingOf(context).top;
    return ListView(
      physics: const NeverScrollableScrollPhysics(),
      padding: EdgeInsets.fromLTRB(Space.gutter, top + 28, Space.gutter, 0),
      children: [
        const Align(alignment: Alignment.centerLeft, child: Skeleton(height: 44, width: 44, radius: 22)),
        const SizedBox(height: 18),
        const Align(alignment: Alignment.centerLeft, child: Skeleton(height: 43, width: 220, radius: 10)),
        const SizedBox(height: 18),
        const Skeleton(height: 46, radius: Radii.pill),
        const SizedBox(height: 24),
        for (var row = 0; row < 2; row++) ...[
          const Row(
            children: [
              Expanded(child: Skeleton(aspectRatio: 2 / 3)),
              SizedBox(width: Space.cardGap),
              Expanded(child: Skeleton(aspectRatio: 2 / 3)),
            ],
          ),
          const SizedBox(height: Space.cardGap),
        ],
      ],
    );
  }
}
