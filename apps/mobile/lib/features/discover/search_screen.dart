import 'dart:async';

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
import '../../data/api.dart';
import '../../data/models.dart';
import '../../core/theme/app_icons.dart';

class SearchScreen extends StatefulWidget {
  const SearchScreen({super.key});

  @override
  State<SearchScreen> createState() => _SearchScreenState();
}

class _SearchScreenState extends State<SearchScreen> {
  final _controller = TextEditingController();
  final _focus = FocusNode();
  Timer? _debounce;
  String _query = '';
  SearchResults? _results;

  /// The query [_results] answer; a newer query never shows an older query's results as its own.
  String? _resultsFor;
  Object? _error;
  bool _busy = false;
  int _ticket = 0;

  @override
  void dispose() {
    _debounce?.cancel();
    _controller.dispose();
    _focus.dispose();
    super.dispose();
  }

  void _onChanged(String v) {
    _debounce?.cancel();
    _debounce = Timer(const Duration(milliseconds: 250), () => _run(v));
  }

  /// "Tüm yapımları göster": every matching title, page by page, for [_resultsFor] (quick results stop at 12).
  CatalogPage? _titlesPage;
  final List<Recommended> _titles = [];
  bool _loadingTitles = false;

  Future<void> _loadTitles() async {
    final q = _resultsFor;
    if (q == null) return;
    final ticket = _ticket;
    setState(() => _loadingTitles = true);
    try {
      final page = await AppScope.read(context).api.searchTitles(q, page: (_titlesPage?.page ?? 0) + 1);
      if (!mounted || ticket != _ticket) return;
      setState(() {
        _titles.addAll(page.items.where((r) => !_titles.any((t) => t.media.id == r.media.id)));
        _titlesPage = page;
      });
    } catch (e) {
      if (mounted) showError(context, e);
    } finally {
      if (mounted) setState(() => _loadingTitles = false);
    }
  }

  Future<void> _run(String v) async {
    final q = v.trim();
    final ticket = ++_ticket;
    setState(() {
      _query = q;
      _error = null;
      _titlesPage = null;
      _titles.clear();
      if (q.length < 2) _results = null;
    });
    if (q.length < 2) return;
    setState(() => _busy = true);
    try {
      final r = await AppScope.read(context).api.search(q);
      if (!mounted || ticket != _ticket) return;
      setState(() {
        _results = r;
        _resultsFor = q;
        _busy = false;
      });
    } catch (e) {
      if (!mounted || ticket != _ticket) return;
      setState(() {
        _error = e;
        _busy = false;
      });
    }
  }

  void _use(String q) {
    _controller.text = q;
    _controller.selection = TextSelection.collapsed(offset: q.length);
    _run(q);
  }

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final app = AppScope.of(context);
    final top = MediaQuery.paddingOf(context).top;
    return Scaffold(
      body: Column(
        children: [
          Padding(
            padding: EdgeInsets.fromLTRB(isCupertino(context) ? Space.gutter : 8, top + 6, isCupertino(context) ? 8 : Space.gutter, 8),
            child: Flex(
              // At accessibility text sizes the field takes the full width and "Vazgeç" moves below it.
              direction: isAccessibilityText(context) ? Axis.vertical : Axis.horizontal,
              crossAxisAlignment: isAccessibilityText(context) ? CrossAxisAlignment.stretch : CrossAxisAlignment.center,
              children: [
                // Android: back arrow leading. iOS: the search field leads and "Vazgeç" trails (HIG, search fields).
                if (!isCupertino(context)) ...[
                  GlassIconButton(icon: AppIcons.back, label: 'Geri', onArtwork: false, onTap: () => context.pop()),
                  const SizedBox(width: 6),
                ],
                _fieldSlot(
                  context,
                  TextField(
                    controller: _controller,
                    focusNode: _focus,
                    autofocus: true,
                    textInputAction: TextInputAction.search,
                    onChanged: _onChanged,
                    onSubmitted: (v) {
                      app.addRecentSearch(v);
                      _run(v);
                    },
                    style: CmType.body(c.fg, size: 16, height: 1.3),
                    decoration: InputDecoration(
                      isDense: true,
                      hintText: 'Film, dizi, oyuncu, yönetmen',
                      hintStyle: CmType.body(c.fgSubtle, size: 16, height: 1.3),
                      filled: true,
                      fillColor: c.surface.withValues(alpha: c.isDark ? 0.7 : 1),
                      contentPadding: const EdgeInsets.symmetric(vertical: 14),
                      prefixIcon: Icon(AppIcons.search, size: 18, color: c.fgMuted),
                      suffixIcon: _controller.text.isEmpty
                          ? null
                          : Pressable(
                              onTap: () {
                                _controller.clear();
                                _run('');
                                _focus.requestFocus();
                              },
                              semanticLabel: 'Aramayı temizle',
                              excludeChildSemantics: true,
                              child: SizedBox.square(dimension: 44, child: Icon(AppIcons.clear, size: 18, color: c.fgMuted)),
                            ),
                      border: OutlineInputBorder(
                        borderRadius: BorderRadius.circular(Radii.pill),
                        borderSide: BorderSide(color: c.lineStrong),
                      ),
                      enabledBorder: OutlineInputBorder(
                        borderRadius: BorderRadius.circular(Radii.pill),
                        borderSide: BorderSide(color: c.lineStrong),
                      ),
                      focusedBorder: OutlineInputBorder(
                        borderRadius: BorderRadius.circular(Radii.pill),
                        borderSide: BorderSide(color: c.fg.withValues(alpha: 0.5)),
                      ),
                    ),
                  ),
                ),
                if (isCupertino(context))
                  Align(
                    alignment: Alignment.centerRight,
                    widthFactor: 1,
                    child: Pressable(
                      onTap: () => context.pop(),
                      semanticLabel: 'Vazgeç',
                      excludeChildSemantics: true,
                      child: Padding(
                        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 12),
                        child: Text('Vazgeç', style: CmType.label(c.fg, size: 16)),
                      ),
                    ),
                  ),
              ],
            ),
          ),
          Expanded(child: _body(context, app)),
        ],
      ),
    );
  }

  /// The field fills the row beside "Vazgeç"; stacked (accessibility sizes) it simply takes the full width.
  Widget _fieldSlot(BuildContext context, Widget field) => isAccessibilityText(context) ? field : Expanded(child: field);

  Widget _body(BuildContext context, AppState app) {
    final c = context.cm;
    final bottom = bottomClearance(context);
    if (_error != null) return ErrorState(error: _error!, onRetry: () => _run(_query));
    if (_query.length < 2) {
      return ListView(
        keyboardDismissBehavior: ScrollViewKeyboardDismissBehavior.onDrag,
        padding: EdgeInsets.fromLTRB(Space.gutter, 12, Space.gutter, bottom),
        children: [
          if (app.recentSearches.isNotEmpty) ...[
            const _Label('Son aramaların'),
            for (final q in app.recentSearches)
              Pressable(
                onTap: () => _use(q),
                semanticLabel: 'Son arama: $q',
                excludeChildSemantics: true,
                child: Padding(
                  padding: const EdgeInsets.symmetric(vertical: 12),
                  child: Row(
                    children: [
                      Icon(AppIcons.history, size: 17, color: c.fgMuted),
                      const SizedBox(width: 12),
                      Text(q, style: CmType.label(c.fg, size: 15)),
                    ],
                  ),
                ),
              ),
            const SizedBox(height: 18),
          ],
          const _Label('Deneyebileceklerin'),
          Wrap(
            spacing: 8,
            runSpacing: 8,
            children: [
              for (final s in const ['Dune', 'Nolan', 'Villeneuve', 'Severance', 'Gerilim']) PillChip(label: s, onTap: () => _use(s)),
            ],
          ),
        ],
      );
    }
    final r = _results;
    final current = r != null && _resultsFor == _query;
    // Loading: nothing to show for this query yet (an older empty answer never reads as "no results").
    if (r == null || (!current && r.media.isEmpty && r.people.isEmpty)) return const _Searching();
    if (current && r.media.isEmpty && r.people.isEmpty) {
      return ListView(
        padding: const EdgeInsets.only(top: 24),
        children: [
          EmptyState(
            icon: AppIcons.noResults,
            title: '“$_query” için sonuç yok',
            body: 'Farklı bir yazım ya da oyuncu, yönetmen adı dene.',
          ),
        ],
      );
    }
    return AnimatedOpacity(
      opacity: _busy ? 0.55 : 1,
      duration: Motion.of(context, Motion.fast),
      child: ListView(
        keyboardDismissBehavior: ScrollViewKeyboardDismissBehavior.onDrag,
        padding: EdgeInsets.fromLTRB(Space.gutter, 8, Space.gutter, bottom),
        children: [
          // The previous query's results stay visible but dimmed while the new one loads.
          if (_busy) const _Searching(inline: true),
          if (r.media.isNotEmpty) ...[
            _Label('Yapımlar · ${_titlesPage?.totalCount ?? r.media.length}'),
            for (final item in _titlesPage == null ? r.media : _titles)
              Pressable(
                onTap: () {
                  app.addRecentSearch(_query);
                  openMedia(context, item.media.id);
                },
                semanticLabel: '${item.media.title}, ${formatYearType(item.media)}, ${formatMatch(item.match.percent)}',
                excludeChildSemantics: true,
                child: Padding(
                  padding: const EdgeInsets.symmetric(vertical: 7),
                  child: AdaptiveRow(
                    leading: SizedBox(
                      width: 44,
                      height: 66,
                      child: ClipRRect(borderRadius: BorderRadius.circular(6), child: Artwork(item.media.posterSmallUrl, cacheWidth: 100)),
                    ),
                    content: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          item.media.title,
                          style: CmType.label(c.fg, size: 15, weight: FontWeight.w600),
                          maxLines: isAccessibilityText(context) ? null : 1,
                          overflow: isAccessibilityText(context) ? null : TextOverflow.ellipsis,
                        ),
                        const SizedBox(height: 2),
                        Text(formatYearType(item.media), style: CmType.meta(c.fgMuted)),
                      ],
                    ),
                    trailing: MatchBadge(item.match.percent, onPage: true, compact: true),
                  ),
                ),
              ),
            // Quick results stop at the API's limit; the full, paged list comes from the catalogue.
            if (_titlesPage?.hasMore ?? r.media.length >= searchLimit) ...[
              const SizedBox(height: 8),
              CmButton(
                label: _titlesPage == null ? 'Tüm yapımları göster' : 'Daha fazla göster',
                variant: ButtonVariant.outline,
                expand: true,
                busy: _loadingTitles,
                onPressed: _loadTitles,
              ),
            ],
            const SizedBox(height: 18),
          ],
          if (r.people.isNotEmpty) ...[
            const _Label('Kişiler'),
            for (final p in r.people)
              Pressable(
                onTap: () => context.go(Uri(path: '/discover', queryParameters: {'person': p.id, 'personName': p.name}).toString()),
                semanticLabel: '${p.name}, ${p.knownFor.take(2).join(', ')}. Yapımlarını keşfet.',
                excludeChildSemantics: true,
                child: Padding(
                  padding: const EdgeInsets.symmetric(vertical: 8),
                  child: AdaptiveRow(
                    leading: Avatar(p.name, size: 44),
                    content: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(p.name, style: CmType.label(c.fg, size: 15, weight: FontWeight.w600)),
                        Text(
                          p.knownFor.take(3).join(' · '),
                          style: CmType.meta(c.fgMuted),
                          maxLines: isAccessibilityText(context) ? 3 : 1,
                          overflow: TextOverflow.ellipsis,
                        ),
                      ],
                    ),
                    // Stacked rows (accessibility sizes) drop the chevron rather than leave it alone on a line.
                    trailing: isAccessibilityText(context) ? null : Icon(AppIcons.disclosure, size: 18, color: c.fgSubtle),
                  ),
                ),
              ),
          ],
          const SizedBox(height: 12),
          CmButton(label: 'Keşfet’e dön', variant: ButtonVariant.ghost, onPressed: () => context.pop()),
        ],
      ),
    );
  }
}

class _Label extends StatelessWidget {
  const _Label(this.text);
  final String text;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(bottom: 8, top: 4),
    child: Semantics(
      header: true,
      child: Text(trUpper(text), style: CmType.eyebrow(context.cm.fgMuted).copyWith(fontSize: 11, letterSpacing: 1.8)),
    ),
  );
}

/// Loading state of a search, spoken and shown; [inline] sits above the previous (dimmed) results.
class _Searching extends StatelessWidget {
  const _Searching({this.inline = false});
  final bool inline;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final row = Semantics(
      liveRegion: true,
      label: 'Aranıyor',
      excludeSemantics: true,
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          const SizedBox.square(dimension: 16, child: CircularProgressIndicator.adaptive(strokeWidth: 2)),
          const SizedBox(width: 10),
          Flexible(child: Text('Aranıyor…', style: CmType.meta(c.fgMuted))),
        ],
      ),
    );
    return inline
        ? Padding(padding: const EdgeInsets.only(bottom: 8), child: row)
        : Padding(
            padding: const EdgeInsets.only(top: 32),
            child: Align(alignment: Alignment.topCenter, child: row),
          );
  }
}
