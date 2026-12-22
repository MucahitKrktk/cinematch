import 'package:flutter/material.dart';

import '../../app/app_state.dart';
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
import '../../data/models.dart';
import '../lists/add_to_list_sheet.dart';
import '../../core/theme/app_icons.dart';

bool inView(InteractionState s, LibraryView v) => switch (v) {
  LibraryView.watchlist => s.inWatchlist,
  LibraryView.watched => s.isWatched,
  LibraryView.liked => s.reaction == Reaction.like,
};

String _addedLine(LibraryView v, DateTime at) => switch (v) {
  LibraryView.watchlist => '${relativeTime(at)} listene eklendi',
  LibraryView.watched => '${relativeTime(at)} izledin',
  LibraryView.liked => '${relativeTime(at)} beğendin',
};

/// Library row (web `LibraryItemRow`): 2:3 poster, serif title, meta, rating, added line and round toggles.
class LibraryRow extends StatelessWidget {
  const LibraryRow({super.key, required this.item, required this.view});
  final LibraryItem item;
  final LibraryView view;

  Future<void> _act(BuildContext context, InteractionAction a) async {
    try {
      await AppScope.read(context).interact(item.media.id, a, source: InteractionSource.library);
    } catch (e) {
      if (context.mounted) showError(context, e);
    }
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final c = context.cm;
    final m = item.media;
    final s = app.knows(m.id) ? app.stateOf(m.id) : item.state;
    app.remember(m.id, item.state);

    if (!inView(s, view)) {
      return _Departed(
        title: m.title,
        view: view,
        onUndo: () => _act(context, switch (view) {
          LibraryView.watchlist => InteractionAction.watchlistAdd,
          LibraryView.watched => InteractionAction.watched,
          LibraryView.liked => InteractionAction.like,
        }),
      );
    }

    return Padding(
      padding: const EdgeInsets.fromLTRB(Space.gutter, 8, Space.gutter, 8),
      child: Pressable(
        onTap: () => openMedia(context, m.id),
        semanticLabel: '${m.title}, ${formatMeta(m)}',
        child: Container(
          padding: const EdgeInsets.all(10),
          decoration: BoxDecoration(
            color: c.surface.withValues(alpha: 0.6),
            borderRadius: BorderRadius.circular(Radii.card),
            border: Border.all(color: c.line),
          ),
          child: AdaptiveRow(
            crossAxisAlignment: CrossAxisAlignment.start,
            spacing: 14,
            leading: SizedBox(
              width: 76,
              child: AspectRatio(
                aspectRatio: 2 / 3,
                child: ClipRRect(borderRadius: BorderRadius.circular(8), child: Artwork(m.posterSmallUrl, cacheWidth: 200)),
              ),
            ),
            content: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  m.title,
                  style: CmType.display(18, color: c.fg).copyWith(height: 1.1),
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                ),
                const SizedBox(height: 4),
                Text(
                  [formatMeta(m), formatGenres(m.genres, 2)].where((x) => x.isNotEmpty).join(' · '),
                  style: CmType.meta(c.fgMuted, size: 12.5),
                  maxLines: 2,
                ),
                const SizedBox(height: 6),
                Wrap(
                  spacing: 10,
                  runSpacing: 4,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  children: [
                    if (s.rating != null)
                      Text('Puanın ${s.rating}/10', style: CmType.number(c.fg, size: 12.5))
                    else if (m.rating != null)
                      RatingBadge(m.rating!.value, size: 12.5),
                    if (item.addedAt != null) Text(_addedLine(view, item.addedAt!), style: CmType.meta(c.fgSubtle, size: 12)),
                  ],
                ),
                const SizedBox(height: 6),
                Wrap(
                  spacing: 0,
                  children: [
                    RoundToggle(
                      icon: AppIcons.watched,
                      activeIcon: AppIcons.check,
                      label: s.isWatched ? 'İzledim (kaldır)' : 'İzledim',
                      on: s.isWatched,
                      tint: Cm.like,
                      size: 36,
                      onTap: () => _act(context, s.isWatched ? InteractionAction.unwatched : InteractionAction.watched),
                    ),
                    RoundToggle(
                      icon: AppIcons.watchlist,
                      activeIcon: AppIcons.watchlistOn,
                      label: s.inWatchlist ? 'İzleme listesinden çıkar' : 'İzleme listesine ekle',
                      on: s.inWatchlist,
                      tint: Cm.watchlist,
                      size: 36,
                      onTap: () => _act(context, s.inWatchlist ? InteractionAction.watchlistRemove : InteractionAction.watchlistAdd),
                    ),
                    RoundToggle(
                      icon: AppIcons.like,
                      activeIcon: AppIcons.likeOn,
                      label: s.reaction == Reaction.like ? 'Beğeniyi kaldır' : 'Beğendim',
                      on: s.reaction == Reaction.like,
                      tint: Cm.like,
                      size: 36,
                      onTap: () => _act(context, s.reaction == Reaction.like ? InteractionAction.clearReaction : InteractionAction.like),
                    ),
                    RoundToggle(
                      icon: AppIcons.addToList,
                      label: 'Listeye ekle',
                      on: false,
                      size: 36,
                      onTap: () => showAddToList(context, m),
                    ),
                  ],
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _Departed extends StatelessWidget {
  const _Departed({required this.title, required this.view, required this.onUndo});
  final String title;
  final LibraryView view;
  final VoidCallback onUndo;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final what = switch (view) {
      LibraryView.watchlist => 'izleme listenden çıkarıldı',
      LibraryView.watched => 'izlediklerinden çıkarıldı',
      LibraryView.liked => 'beğendiklerinden çıkarıldı',
    };
    return Padding(
      padding: const EdgeInsets.fromLTRB(Space.gutter, 8, Space.gutter, 8),
      child: Semantics(
        liveRegion: true,
        child: CustomPaint(
          painter: DashedBorderPainter(color: c.lineStrong),
          child: Padding(
            padding: const EdgeInsets.fromLTRB(16, 6, 6, 6),
            child: Row(
              children: [
                Expanded(child: Text('$title $what.', style: CmType.body(c.fgMuted, size: 14), maxLines: 2)),
                CmButton(
                  label: 'Geri al',
                  icon: AppIcons.undo,
                  variant: ButtonVariant.ghost,
                  size: ButtonSize.sm,
                  tint: c.fg,
                  onPressed: onUndo,
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

// Shared by list rows.
class PosterThumb extends StatelessWidget {
  const PosterThumb(this.url, {super.key, this.width = 64});
  final String? url;
  final double width;

  @override
  Widget build(BuildContext context) => SizedBox(
    width: width,
    child: AspectRatio(
      aspectRatio: 2 / 3,
      child: ClipRRect(borderRadius: BorderRadius.circular(8), child: Artwork(url, cacheWidth: 180)),
    ),
  );
}
