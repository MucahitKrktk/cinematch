import 'dart:math' as math;

import 'package:flutter/material.dart';

import '../../app/app_state.dart';
import '../../core/theme/app_icons.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/util/format.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/media_cards.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../data/models.dart';
import '../lists/add_to_list_sheet.dart';

bool inView(InteractionState s, LibraryView v) => switch (v) {
  LibraryView.watchlist => s.inWatchlist,
  LibraryView.watched => s.isWatched,
  LibraryView.loved => s.isWatched && s.reaction == Reaction.like,
  LibraryView.taste => !s.isWatched && s.reaction == Reaction.like,
};

/// The titles of a library view as stills stacked like the cards in a wallet: each shows its top edge, the last one
/// all of itself. Cards read their state from the app cache, so one that no longer belongs here leaves at once.
class WalletStack extends StatelessWidget {
  const WalletStack({super.key, required this.items, required this.view, required this.empty});
  final List<LibraryItem> items;
  final LibraryView view;

  /// Shown when every loaded title has left the view.
  final Widget empty;

  static const _full = 250.0;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    for (final i in items) {
      app.remember(i.media.id, i.state);
    }
    final shown = items.where((i) => inView(app.knows(i.media.id) ? app.stateOf(i.media.id) : i.state, view)).toList();
    if (shown.isEmpty) return empty;
    final text = MediaQuery.textScalerOf(context);
    // Two title lines and the meta line always fit in the visible edge.
    final step = math.max(116.0, 38 + text.scale(22) * 2.2 + text.scale(15) * 1.35);
    final full = math.max(_full, step + 60);
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 10),
      child: SizedBox(
        height: step * (shown.length - 1) + full,
        child: Stack(
          children: [
            for (final (n, item) in shown.indexed)
              AnimatedPositioned(
                key: ValueKey(item.media.id),
                duration: Motion.of(context, Motion.slow),
                curve: Motion.emphasized,
                top: step * n,
                left: 0,
                right: 0,
                height: full,
                child: _WalletCard(item: item, view: view),
              ),
          ],
        ),
      ),
    );
  }
}

class _WalletCard extends StatelessWidget {
  const _WalletCard({required this.item, required this.view});
  final LibraryItem item;
  final LibraryView view;

  Future<void> _act(BuildContext context, List<InteractionAction> actions, {String? done, List<InteractionAction> undo = const []}) async {
    final app = AppScope.read(context);
    final messenger = ScaffoldMessenger.of(context);
    Future<void> run(List<InteractionAction> all) async {
      for (final a in all) {
        await app.interact(item.media.id, a, source: InteractionSource.library);
      }
    }

    try {
      await run(actions);
      if (done != null) showMessageOn(messenger, '${item.media.title} $done.', onAction: () => run(undo));
    } catch (e) {
      showMessageOn(messenger, errorMessage(e));
    }
  }

  Future<void> _more(BuildContext context, InteractionState s) async {
    final action = await showCmSheet<VoidCallback>(
      context,
      title: item.media.title,
      builder: (sheet) => Column(
        children: [
          if (!s.isWatched)
            SheetRow(
              icon: AppIcons.watched,
              label: 'İzledim',
              hint: 'Listenden Kütüphanene geçer',
              onTap: () => Navigator.pop(
                sheet,
                () => _act(
                  context,
                  const [InteractionAction.watched],
                  done: 'kütüphanene eklendi',
                  undo: const [InteractionAction.unwatched, InteractionAction.watchlistAdd],
                ),
              ),
            ),
          SheetRow(
            icon: AppIcons.addToList,
            label: 'Bir listeme koy',
            hint: 'Kendi oluşturduğun listeler',
            onTap: () => Navigator.pop(sheet, () => showAddToList(context, item.media)),
          ),
          SheetRow(
            icon: AppIcons.remove,
            label: s.isWatched ? 'Kütüphanemden çıkar' : 'Listemden çıkar',
            onTap: () => Navigator.pop(
              sheet,
              () => s.isWatched
                  ? _act(
                      context,
                      const [InteractionAction.unwatched],
                      done: 'kütüphanenden çıkarıldı',
                      undo: const [InteractionAction.watched],
                    )
                  : _act(
                      context,
                      const [InteractionAction.watchlistRemove],
                      done: 'listenden çıkarıldı',
                      undo: const [InteractionAction.watchlistAdd],
                    ),
            ),
          ),
        ],
      ),
    );
    if (context.mounted) action?.call();
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final m = item.media;
    final s = app.knows(m.id) ? app.stateOf(m.id) : item.state;
    final loved = s.reaction == Reaction.like;
    final meta = [formatMeta(m), if (s.rating != null) 'Puanın ${s.rating}/10'].where((x) => x.isNotEmpty).join(' · ');
    const radius = BorderRadius.all(Radius.circular(32));
    return DecoratedBox(
      decoration: const BoxDecoration(
        borderRadius: radius,
        boxShadow: [BoxShadow(color: Color(0x80000000), blurRadius: 24, offset: Offset(0, -6))],
      ),
      child: Stack(
        fit: StackFit.expand,
        children: [
          Pressable(
            onTap: () => openMedia(context, m.id),
            semanticLabel: '${m.title}, $meta',
            excludeChildSemantics: true,
            borderRadius: radius,
            child: ClipRRect(
              borderRadius: radius,
              child: Stack(
                fit: StackFit.expand,
                children: [
                  Artwork(m.backdropUrl ?? m.posterUrl, cacheWidth: 1100, alignment: const Alignment(0, -0.3)),
                  const Scrim(from: Alignment.topCenter, to: Alignment.bottomCenter, stops: [0, 0.42, 0.8], strength: 0.85),
                  Positioned(
                    left: 22,
                    right: view == LibraryView.watchlist ? 66 : 112,
                    top: 17,
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          m.title,
                          style: CmType.display(22, color: Cm.mediaFg),
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                        ),
                        const SizedBox(height: 3),
                        Text(meta, style: CmType.label(Cm.mediaMuted, size: 14), maxLines: 1, overflow: TextOverflow.ellipsis),
                      ],
                    ),
                  ),
                  // A hairline of light along the top edge separates a dark still from the one behind it.
                  const Positioned.fill(
                    child: DecoratedBox(
                      decoration: BoxDecoration(
                        borderRadius: radius,
                        border: Border.fromBorderSide(BorderSide(color: Color(0x29FFFFFF))),
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
          Positioned(
            top: 9,
            right: 12,
            child: Row(
              children: [
                if (view != LibraryView.watchlist)
                  _CardButton(
                    icon: loved ? AppIcons.likeOn : AppIcons.like,
                    label: '${m.title}: sevdim',
                    on: loved,
                    onTap: () => _act(context, [loved ? InteractionAction.clearReaction : InteractionAction.like]),
                  ),
                _CardButton(icon: AppIcons.more, label: '${m.title}: diğer işlemler', onTap: () => _more(context, s)),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _CardButton extends StatelessWidget {
  const _CardButton({required this.icon, required this.label, required this.onTap, this.on});
  final IconData icon;
  final String label;
  final bool? on;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Pressable(
    onTap: onTap,
    semanticLabel: label,
    toggled: on,
    excludeChildSemantics: true,
    borderRadius: BorderRadius.circular(22),
    child: SizedBox.square(
      dimension: 44,
      child: Icon(
        icon,
        size: 23,
        color: Cm.mediaFg,
        shadows: const [Shadow(color: Color(0x80000000), blurRadius: 8)],
      ),
    ),
  );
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
      child: ClipRRect(borderRadius: BorderRadius.circular(10), child: Artwork(url, cacheWidth: 180)),
    ),
  );
}
