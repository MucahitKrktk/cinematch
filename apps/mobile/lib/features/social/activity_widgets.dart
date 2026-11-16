import 'package:flutter/material.dart';

import '../../app/app_state.dart';
import '../../core/theme/app_icons.dart';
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

/// "Son paylaşımlar": reviews by the members you follow. Shows nothing while there is nothing to show (or it failed):
/// the screen's subject is people, the feed is a bonus.
class FeedSection extends StatelessWidget {
  const FeedSection({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return PagedSection<FeedItem>(
      reloadKey: app.revision,
      fetch: (page) => app.api.feed(page: page),
      keyOf: (f) => f.reviewId,
      autoLoad: false,
      loading: const SizedBox.shrink(),
      empty: (_) => const SizedBox.shrink(),
      header: (context, _) => Gutter(
        bottom: 10,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Semantics(header: true, child: Text('Son paylaşımlar', style: CmType.section(context.cm.fg))),
            const SizedBox(height: 2),
            Text('Takip ettiklerinin yazdığı yorumlar.', style: CmType.meta(context.cm.fgMuted)),
          ],
        ),
      ),
      itemBuilder: (context, f) => _FeedRow(item: f),
    );
  }
}

class _FeedRow extends StatefulWidget {
  const _FeedRow({required this.item});
  final FeedItem item;

  @override
  State<_FeedRow> createState() => _FeedRowState();
}

class _FeedRowState extends State<_FeedRow> {
  late bool _revealed = !widget.item.containsSpoilers;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final f = widget.item;
    return Gutter(
      bottom: 10,
      child: Container(
        padding: const EdgeInsets.all(14),
        decoration: BoxDecoration(
          color: c.surface.withValues(alpha: 0.5),
          borderRadius: BorderRadius.circular(Radii.card),
          border: Border.all(color: c.line),
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Pressable(
              onTap: () => openMember(context, f.authorId),
              semanticLabel: '${f.authorName}, ${relativeTime(f.createdAt)}. Profili aç.',
              excludeChildSemantics: true,
              // A Wrap, not a Row: at the largest text sizes the time moves under the name instead of overflowing.
              child: Wrap(
                crossAxisAlignment: WrapCrossAlignment.center,
                spacing: 10,
                runSpacing: 4,
                children: [
                  Avatar(f.authorName, size: 28),
                  Text(f.authorName, style: CmType.label(c.fg, size: 14, weight: FontWeight.w600)),
                  Text(relativeTime(f.createdAt), style: CmType.meta(c.fgSubtle, size: 12.5)),
                ],
              ),
            ),
            const SizedBox(height: 10),
            Pressable(
              onTap: () => openMedia(context, f.mediaId),
              semanticLabel: [
                f.mediaTitle,
                if (f.mediaYear != null) '${f.mediaYear}',
                if (f.rating != null) '${f.rating} puan verdi',
                'Yapımı aç',
              ].join(', '),
              excludeChildSemantics: true,
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  ClipRRect(
                    borderRadius: BorderRadius.circular(8),
                    child: SizedBox(width: 48, height: 72, child: Artwork(f.posterSmallUrl)),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          f.mediaTitle,
                          style: CmType.display(21, color: c.fg, weight: FontWeight.w600).copyWith(height: 1.15),
                        ),
                        const SizedBox(height: 4),
                        Wrap(
                          crossAxisAlignment: WrapCrossAlignment.center,
                          spacing: 8,
                          children: [
                            if (f.mediaYear != null) Text('${f.mediaYear}', style: CmType.meta(c.fgMuted)),
                            if (f.rating != null)
                              Text.rich(
                                TextSpan(
                                  children: [
                                    WidgetSpan(
                                      alignment: PlaceholderAlignment.middle,
                                      child: Padding(
                                        padding: const EdgeInsets.only(right: 3),
                                        child: Icon(AppIcons.starOn, size: 14, color: Cm.star),
                                      ),
                                    ),
                                    TextSpan(text: '${f.rating}/10', style: CmType.number(c.fg)),
                                  ],
                                ),
                              ),
                          ],
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 10),
            if (_revealed)
              Text(f.bodyTruncated ? '${f.body}…' : f.body, style: CmType.body(c.fg, size: 14.5, height: 1.5))
            else
              Pressable(
                onTap: () => setState(() => _revealed = true),
                semanticLabel: 'Spoiler içeriyor. Göstermek için dokun.',
                excludeChildSemantics: true,
                child: Padding(
                  padding: const EdgeInsets.symmetric(vertical: 6),
                  child: Row(
                    children: [
                      Icon(AppIcons.hidden, size: 16, color: c.fgMuted),
                      const SizedBox(width: 8),
                      Flexible(child: Text('Spoiler içeriyor — göstermek için dokun', style: CmType.body(c.fgMuted, size: 14))),
                    ],
                  ),
                ),
              ),
          ],
        ),
      ),
    );
  }
}

/// Bildirimler: new followers and reviews by followed members. Opening it marks everything as read; rows that were new
/// keep their "Yeni" mark while the screen stays open.
class NotificationsScreen extends StatelessWidget {
  const NotificationsScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return CmPage(
      title: 'Bildirimler',
      slivers: [
        SliverToBoxAdapter(
          child: Gutter(
            bottom: 22,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Eyebrow('Bildirimler'),
                const SizedBox(height: 8),
                Semantics(
                  header: true,
                  child: DisplayHeading(
                    'Senden sonra neler oldu?',
                    style: CmType.display(34, color: context.cm.fg, weight: FontWeight.w600),
                  ),
                ),
                const SizedBox(height: 8),
                Text(
                  'Seni takip etmeye başlayanlar ve takip ettiklerinin yeni yorumları.',
                  style: CmType.body(context.cm.fgMuted, size: 15),
                ),
              ],
            ),
          ),
        ),
        SliverToBoxAdapter(
          child: Loader<NotificationList>(
            load: () async {
              final list = await app.api.notifications();
              // Best effort: a failed mark only means the badge stays until the next visit.
              if (list.unreadCount > 0) app.api.markNotificationsSeen().then((_) => app.notificationsSeen()).catchError((_) {});
              return list;
            },
            errorTitle: 'Bildirimler açılamadı',
            loading: const Gutter(child: Skeleton(height: 220)),
            builder: (context, list, _) => list.items.isEmpty
                ? EmptyState(
                    title: 'Henüz bir bildirim yok',
                    body: 'Zevkine güvendiğin üyeleri takip et; yeni yorum yazdıklarında burada görürsün.',
                    icon: AppIcons.people,
                  )
                : Column(
                    children: [
                      for (final n in list.items) _NotificationRow(item: n),
                      SizedBox(height: bottomClearance(context, 32)),
                    ],
                  ),
          ),
        ),
      ],
    );
  }
}

class _NotificationRow extends StatelessWidget {
  const _NotificationRow({required this.item});
  final AppNotification item;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final n = item;
    final review = n.kind == NotificationKind.followeeReview && n.mediaId != null;
    final text = review ? '${n.actorName}, ${n.mediaTitle} için yorum yazdı.' : '${n.actorName} seni takip etmeye başladı.';
    return Gutter(
      bottom: 10,
      child: Pressable(
        onTap: () => review ? openMedia(context, n.mediaId!) : openMember(context, n.actorId),
        semanticLabel: '${n.isUnread ? 'Yeni. ' : ''}$text ${relativeTime(n.occurredAt)}',
        excludeChildSemantics: true,
        child: Container(
          padding: const EdgeInsets.all(14),
          decoration: BoxDecoration(
            color: n.isUnread ? c.surface : c.surface.withValues(alpha: 0.5),
            borderRadius: BorderRadius.circular(Radii.card),
            border: Border.all(color: n.isUnread ? c.lineStrong : c.line),
          ),
          child: Row(
            children: [
              Avatar(n.actorName, size: 40),
              const SizedBox(width: 12),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(text, style: CmType.body(c.fg, size: 14.5, height: 1.35)),
                    const SizedBox(height: 2),
                    Text(relativeTime(n.occurredAt), style: CmType.meta(c.fgSubtle, size: 12.5)),
                  ],
                ),
              ),
              if (n.isUnread) ...[
                const SizedBox(width: 10),
                Container(
                  padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                  decoration: BoxDecoration(color: Cm.cream, borderRadius: BorderRadius.circular(Radii.pill)),
                  child: Text('Yeni', style: CmType.label(Cm.creamFg, size: 11, weight: FontWeight.w600)),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

/// The bell on Home: a cream dot with the count while something is new. The count is read when Home appears and
/// again whenever the app's data changes; it clears as soon as the notifications have been opened.
class NotificationBell extends StatefulWidget {
  const NotificationBell({super.key});

  @override
  State<NotificationBell> createState() => _NotificationBellState();
}

class _NotificationBellState extends State<NotificationBell> {
  int _unread = 0;
  int? _loadedFor;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final app = AppScope.of(context);
    if (_loadedFor == app.revision) return;
    _loadedFor = app.revision;
    app.api
        .unreadNotifications()
        .then((n) {
          if (mounted) setState(() => _unread = n);
        })
        .catchError((_) {});
  }

  @override
  Widget build(BuildContext context) => Stack(
    clipBehavior: Clip.none,
    children: [
      GlassIconButton(
        icon: AppIcons.bell,
        label: _unread == 0 ? 'Bildirimler' : 'Bildirimler, $_unread yeni',
        onTap: () => openNotifications(context),
      ),
      if (_unread > 0)
        Positioned(
          top: 2,
          right: 2,
          child: IgnorePointer(
            child: Container(
              constraints: const BoxConstraints(minWidth: 18, minHeight: 18),
              padding: const EdgeInsets.symmetric(horizontal: 5),
              alignment: Alignment.center,
              decoration: BoxDecoration(color: Cm.cream, borderRadius: BorderRadius.circular(Radii.pill)),
              child: Text(
                _unread >= 99 ? '99+' : '$_unread',
                textScaler: TextScaler.noScaling,
                style: CmType.number(Cm.creamFg, size: 10.5),
              ),
            ),
          ),
        ),
    ],
  );
}
