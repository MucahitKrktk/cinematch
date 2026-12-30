import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/app_icons.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/paging.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import '../lists/list_widgets.dart';
import 'library_row.dart';

/// "Filmlerim": Listem (will watch, with the member's own lists as folders) beside Kütüphanem (already watched, where
/// a heart marks the loved ones).
class LibraryScreen extends StatefulWidget {
  const LibraryScreen({super.key, this.initialTab});

  /// `/library?view=`: watchlist, watched or loved.
  final String? initialTab;

  @override
  State<LibraryScreen> createState() => _LibraryScreenState();
}

class _LibraryScreenState extends State<LibraryScreen> {
  late LibraryView _view = _parse(widget.initialTab) ?? LibraryView.watchlist;
  MediaType? _type;
  int _refresh = 0;

  /// The first title's still lights the page.
  String? _light;

  static LibraryView? _parse(String? key) =>
      const [LibraryView.watchlist, LibraryView.watched, LibraryView.loved].where((v) => v.name == key).firstOrNull;

  @override
  void didUpdateWidget(covariant LibraryScreen old) {
    super.didUpdateWidget(old);
    final next = _parse(widget.initialTab);
    if (widget.initialTab != old.initialTab && next != null) setState(() => _view = next);
  }

  Future<PageOf<LibraryItem>> _fetch(int page) async {
    final view = _view, type = _type;
    // Type filtering happens on the server (GET /library?type=…), so every page holds only matching titles.
    final result = await AppScope.read(context).api.library(view, type: type, page: page);
    if (mounted && page == 1 && view == _view && type == _type) {
      final media = result.items.firstOrNull?.media;
      setState(() => _light = media?.backdropSmallUrl ?? media?.posterSmallUrl);
    }
    return result;
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final c = context.cm;
    final top = MediaQuery.paddingOf(context).top;
    final listed = _view == LibraryView.watchlist;
    void toggleType(MediaType t) => setState(() => _type = _type == t ? null : t);
    return Scaffold(
      body: Stack(
        children: [
          Positioned.fill(child: Ambient(_light)),
          RefreshIndicator.adaptive(
            onRefresh: () async => setState(() => _refresh++),
            color: c.fg,
            backgroundColor: c.surfaceRaised,
            edgeOffset: top,
            child: CustomScrollView(
              slivers: [
                SliverPadding(
                  padding: EdgeInsets.fromLTRB(Space.gutter, top + 18, Space.gutter, 0),
                  sliver: SliverToBoxAdapter(
                    child: Semantics(
                      header: true,
                      child: DisplayHeading('Filmlerim', style: CmType.display(43, color: c.fg)),
                    ),
                  ),
                ),
                SliverToBoxAdapter(
                  child: Loader<LibraryCounts>(
                    reloadKey: app.revision,
                    load: app.api.libraryCounts,
                    loading: const SizedBox(height: 60),
                    builder: (context, counts, _) => Padding(
                      padding: const EdgeInsets.fromLTRB(Space.gutter, 8, Space.gutter, 4),
                      child: Wrap(
                        spacing: 22,
                        children: [
                          _tab('Listem', counts.watchlist, listed, () => setState(() => _view = LibraryView.watchlist)),
                          _tab('Kütüphanem', counts.watched, !listed, () => setState(() => _view = LibraryView.watched)),
                        ],
                      ),
                    ),
                  ),
                ),
                if (listed) SliverToBoxAdapter(child: ListFolders(key: ValueKey(_refresh))),
                SliverPadding(
                  padding: const EdgeInsets.fromLTRB(Space.gutter, 8, Space.gutter, 16),
                  sliver: SliverToBoxAdapter(
                    child: Wrap(
                      spacing: 8,
                      runSpacing: 8,
                      children: [
                        PillChip(label: 'Film', selected: _type == MediaType.movie, onTap: () => toggleType(MediaType.movie)),
                        PillChip(label: 'Dizi', selected: _type == MediaType.tvShow, onTap: () => toggleType(MediaType.tvShow)),
                        if (!listed)
                          PillChip(
                            label: 'Sevdiklerim',
                            icon: _view == LibraryView.loved ? AppIcons.likeOn : AppIcons.like,
                            selected: _view == LibraryView.loved,
                            onTap: () => setState(() => _view = _view == LibraryView.loved ? LibraryView.watched : LibraryView.loved),
                          ),
                      ],
                    ),
                  ),
                ),
                SliverToBoxAdapter(
                  child: PagedSection<LibraryItem>(
                    key: ValueKey((_view, _refresh)),
                    reloadKey: _type,
                    fetch: _fetch,
                    keyOf: (item) => item.media.id,
                    loading: const Padding(
                      padding: EdgeInsets.symmetric(horizontal: 10),
                      child: Column(children: [Skeleton(height: 116, radius: 32), SizedBox(height: 8), Skeleton(height: 250, radius: 32)]),
                    ),
                    itemsBuilder: (context, items) => WalletStack(items: items, view: _view, empty: _empty(context)),
                    empty: _empty,
                    footerPadding: const EdgeInsets.fromLTRB(Space.gutter, 18, Space.gutter, 8),
                  ),
                ),
                SliverToBoxAdapter(child: SizedBox(height: bottomClearance(context, 32))),
              ],
            ),
          ),
        ],
      ),
    );
  }

  Widget _tab(String label, int count, bool selected, VoidCallback onTap) {
    final c = context.cm;
    return Pressable(
      onTap: onTap,
      semanticLabel: '$label, $count',
      selected: selected,
      excludeChildSemantics: true,
      haptic: true,
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 10),
        child: Text.rich(
          TextSpan(
            text: label,
            children: [TextSpan(text: '  $count', style: CmType.number(selected ? c.fgMuted : c.fgSubtle, size: 15))],
          ),
          style: CmType.label(selected ? c.fg : c.fgSubtle, size: 20, weight: FontWeight.w600),
        ),
      ),
    );
  }

  Widget _empty(BuildContext context) {
    final swipes = _view != LibraryView.watchlist;
    return Padding(
      padding: const EdgeInsets.only(top: 12),
      child: EmptyState(
        icon: switch (_view) {
          LibraryView.watched => AppIcons.watched,
          LibraryView.loved => AppIcons.like,
          _ => AppIcons.watchlist,
        },
        title: _type == null ? _view.emptyTitle : 'Bu türde yapım yok.',
        body: _type == null ? _view.emptyBody : 'Seçili türe yeniden dokunarak hepsini görebilirsin.',
        action: _type == null && _view != LibraryView.loved
            ? CmButton(
                label: swipes ? 'Kaydırarak keşfet' : 'Keşfet’e git',
                icon: swipes ? AppIcons.swipe() : AppIcons.search,
                onPressed: () => context.go(swipes ? '/swipe' : '/discover'),
              )
            : null,
      ),
    );
  }
}
