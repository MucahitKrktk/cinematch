import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/util/text_size.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/paging.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import '../lists/list_widgets.dart';
import 'library_row.dart';
import '../../core/theme/app_icons.dart';

enum LibraryTab { watchlist, liked, watched, lists }

class LibraryScreen extends StatefulWidget {
  const LibraryScreen({super.key, this.initialTab});
  final String? initialTab;

  @override
  State<LibraryScreen> createState() => _LibraryScreenState();
}

class _LibraryScreenState extends State<LibraryScreen> {
  late LibraryTab _tab = _parse(widget.initialTab) ?? LibraryTab.watchlist;
  MediaType? _type;
  int _refresh = 0;

  static LibraryTab? _parse(String? key) => LibraryTab.values.where((t) => t.name == key).firstOrNull;

  @override
  void didUpdateWidget(covariant LibraryScreen old) {
    super.didUpdateWidget(old);
    final next = _parse(widget.initialTab);
    if (widget.initialTab != old.initialTab && next != null) setState(() => _tab = next);
  }

  LibraryView? get _view => switch (_tab) {
    LibraryTab.watchlist => LibraryView.watchlist,
    LibraryTab.watched => LibraryView.watched,
    LibraryTab.liked => LibraryView.liked,
    LibraryTab.lists => null,
  };

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final top = MediaQuery.paddingOf(context).top;
    final view = _view;
    return Scaffold(
      body: RefreshIndicator.adaptive(
        onRefresh: () async => setState(() => _refresh++),
        color: context.cm.fg,
        backgroundColor: context.cm.surfaceRaised,
        edgeOffset: top,
        child: CustomScrollView(
          slivers: [
            SliverPadding(
              padding: EdgeInsets.fromLTRB(Space.gutter, top + 24, Space.gutter, 18),
              sliver: SliverToBoxAdapter(
                child: view == null
                    ? const EditorialHeader(
                        eyebrow: 'Kütüphanem',
                        title: 'Kendi',
                        accent: 'koleksiyonların',
                        lead: 'Ruh haline, arkadaşlarına ya da bir hafta sonuna göre listeler oluştur.',
                      )
                    : EditorialHeader(eyebrow: 'Kütüphanem', title: view.title, accent: view.accent),
              ),
            ),
            SliverToBoxAdapter(
              child: Loader<(LibraryCounts, int)>(
                reloadKey: app.revision,
                load: () async => (await app.api.libraryCounts(), (await app.api.lists()).length),
                loading: const SizedBox(height: 52),
                builder: (context, data, _) => _Tabs(tab: _tab, counts: data.$1, lists: data.$2, onSelect: (t) => setState(() => _tab = t)),
              ),
            ),
            if (view != null) ...[
              SliverPadding(
                padding: const EdgeInsets.fromLTRB(Space.gutter, 16, Space.gutter, 6),
                sliver: SliverToBoxAdapter(
                  child: Align(
                    alignment: Alignment.centerLeft,
                    child: SegmentedControl<MediaType?>(
                      label: 'İçerik türü',
                      options: const [(null, 'Tümü'), (MediaType.movie, 'Film'), (MediaType.tvShow, 'Dizi')],
                      value: _type,
                      onChanged: (t) => setState(() => _type = t),
                    ),
                  ),
                ),
              ),
              SliverToBoxAdapter(
                child: _ViewList(key: ValueKey((view, _refresh)), view: view, type: _type),
              ),
            ] else
              SliverToBoxAdapter(child: ListsTab(key: ValueKey(_refresh))),
            SliverToBoxAdapter(child: SizedBox(height: bottomClearance(context, 32))),
          ],
        ),
      ),
    );
  }
}

class _Tabs extends StatelessWidget {
  const _Tabs({required this.tab, required this.counts, required this.lists, required this.onSelect});
  final LibraryTab tab;
  final LibraryCounts counts;
  final int lists;
  final ValueChanged<LibraryTab> onSelect;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final items = [
      (LibraryTab.watchlist, 'İzlenecek', counts.watchlist),
      (LibraryTab.liked, 'Beğenilen', counts.liked),
      (LibraryTab.watched, 'İzlenen', counts.watched),
      (LibraryTab.lists, 'Listeler', lists),
    ];
    // Accessibility sizes: the tabs keep their full-size labels and scroll sideways instead of shrinking.
    if (isAccessibilityText(context)) {
      return Container(
        decoration: BoxDecoration(
          border: Border(bottom: BorderSide(color: c.line)),
        ),
        child: SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          padding: const EdgeInsets.symmetric(horizontal: Space.gutter - 4),
          child: Row(
            children: [
              for (final (t, label, n) in items)
                _tab(
                  context,
                  t,
                  label,
                  n,
                  Padding(padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 10), child: _label(c, t, label, n)),
                ),
            ],
          ),
        ),
      );
    }
    return Container(
      decoration: BoxDecoration(
        border: Border(bottom: BorderSide(color: c.line)),
      ),
      height: 56,
      padding: const EdgeInsets.symmetric(horizontal: Space.gutter - 4),
      // Four equal tabs on every phone, the count under the name; a label shrinks a little rather than scrolling out of view.
      child: Row(
        children: [
          for (final (t, label, n) in items)
            Expanded(
              child: _tab(context, t, label, n, FittedBox(fit: BoxFit.scaleDown, child: _label(c, t, label, n, stacked: true))),
            ),
        ],
      ),
    );
  }

  Widget _tab(BuildContext context, LibraryTab t, String label, int n, Widget child) => Pressable(
    onTap: () => onSelect(t),
    semanticLabel: '$label, $n',
    selected: t == tab,
    excludeChildSemantics: true,
    haptic: true,
    borderRadius: BorderRadius.zero,
    child: Container(
      padding: const EdgeInsets.symmetric(horizontal: 2),
      margin: const EdgeInsets.symmetric(horizontal: 2),
      decoration: BoxDecoration(
        border: Border(bottom: BorderSide(color: t == tab ? context.cm.fg : Colors.transparent, width: 2)),
      ),
      alignment: Alignment.center,
      child: child,
    ),
  );

  Widget _label(CmColors c, LibraryTab t, String label, int n, {bool stacked = false}) => Flex(
    direction: stacked ? Axis.vertical : Axis.horizontal,
    mainAxisSize: MainAxisSize.min,
    children: [
      Text(label, style: CmType.label(t == tab ? c.fg : c.fgMuted, size: 14, weight: t == tab ? FontWeight.w600 : FontWeight.w500)),
      SizedBox(width: stacked ? 0 : 5, height: stacked ? 1 : 0),
      Text('$n', style: CmType.number(c.fgSubtle, size: 12.5, weight: FontWeight.w500)),
    ],
  );
}

/// One library view. Rows read their state live from the app cache: a title toggled out of this view stays in place as a
/// dashed "Geri al" line until you leave the view, so a mistaken tap is one tap to undo.
class _ViewList extends StatelessWidget {
  const _ViewList({super.key, required this.view, required this.type});
  final LibraryView view;
  final MediaType? type;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.read(context);
    final swipes = view == LibraryView.liked || view == LibraryView.watched; // filled from the Kaydır tab
    // Type filtering happens on the server (GET /library?type=…), so every page holds only matching titles.
    return PagedSection<LibraryItem>(
      reloadKey: type,
      fetch: (page) => app.api.library(view, type: type, page: page),
      keyOf: (item) => item.media.id,
      loading: const Padding(
        padding: EdgeInsets.all(Space.gutter),
        child: Column(children: [Skeleton(height: 120), SizedBox(height: 12), Skeleton(height: 120)]),
      ),
      header: (context, _) => const SizedBox(height: 8),
      itemBuilder: (context, item) => LibraryRow(key: ValueKey(item.media.id), item: item, view: view),
      empty: (context) => Padding(
        padding: const EdgeInsets.only(top: 20),
        child: EmptyState(
          icon: switch (view) {
            LibraryView.watchlist => AppIcons.watchlist,
            LibraryView.watched => AppIcons.watched,
            LibraryView.liked => AppIcons.like,
          },
          title: type == null ? view.emptyTitle : 'Bu türde yapım yok.',
          body: type == null ? view.emptyBody : 'Türü “Tümü” yaparak hepsini görebilirsin.',
          action: type == null
              ? CmButton(
                  label: swipes ? 'Kaydırarak keşfet' : 'Keşfet’e git',
                  icon: swipes ? AppIcons.swipe() : AppIcons.discover(),
                  onPressed: () => context.go(swipes ? '/swipe' : '/discover'),
                )
              : null,
        ),
      ),
    );
  }
}
