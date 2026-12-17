import 'package:flutter/services.dart';

import '../../data/config.dart';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/util/format.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/media_cards.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/paging.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import '../lists/list_widgets.dart';
import 'library_row.dart';
import '../../core/theme/app_icons.dart';

class ListDetailScreen extends StatelessWidget {
  const ListDetailScreen({super.key, required this.id});
  final String id;

  Future<void> _delete(BuildContext context, ListSummary list) async {
    final ok = await confirm(
      context,
      title: 'Liste silinsin mi?',
      body: '“${list.name}” ve içindeki ${list.itemCount} yapımın listeyle bağı silinecek. Yapımlar kütüphanende kalır.',
      action: 'Listeyi sil',
      destructive: true,
    );
    if (!ok || !context.mounted) return;
    try {
      await AppScope.read(context).mutate((api) => api.deleteList(list.id));
      if (!context.mounted) return;
      showMessage(context, '“${list.name}” silindi.');
      context.pop();
    } catch (e) {
      if (context.mounted) showError(context, e);
    }
  }

  Future<void> _remove(BuildContext context, ListDetail detail, ListItem item) async {
    final app = AppScope.read(context);
    try {
      await app.mutate((api) => api.setListMembership(detail.summary.id, item.media.id, false));
      if (context.mounted) {
        showMessage(
          context,
          '${item.media.title} listeden çıkarıldı.',
          onAction: () => app.mutate((api) => api.setListMembership(detail.summary.id, item.media.id, true)),
        );
      }
    } catch (e) {
      if (context.mounted) showError(context, e);
    }
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return CmPage(
      title: 'Liste',
      slivers: [
        SliverToBoxAdapter(
          child: Loader<ListDetail>(
            reloadKey: app.revision,
            load: () => app.api.listDetail(id),
            errorTitle: 'Liste açılamadı',
            builder: (context, d, _) {
              final c = context.cm;
              final l = d.summary;
              return Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Gutter(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Eyebrow('${l.itemCount} yapım · ${relativeTime(l.updatedAt)} güncellendi'),
                        const SizedBox(height: 10),
                        Semantics(
                          header: true,
                          child: DisplayHeading(
                            l.name,
                            style: CmType.display(36, color: c.fg, weight: FontWeight.w600),
                          ),
                        ),
                        if (l.description != null) ...[
                          const SizedBox(height: 8),
                          Text(l.description!, style: CmType.body(c.fgMuted, size: 15)),
                        ],
                        const SizedBox(height: 18),
                        Wrap(
                          spacing: 8,
                          runSpacing: 8,
                          children: [
                            if (l.isPublic && AppConfig.sharedListUrl(l.id) != null)
                              IntrinsicWidth(
                                child: CmButton(
                                  label: 'Bağlantıyı kopyala',
                                  icon: AppIcons.copy,
                                  variant: ButtonVariant.secondary,
                                  size: ButtonSize.sm,
                                  onPressed: () async {
                                    await Clipboard.setData(ClipboardData(text: AppConfig.sharedListUrl(l.id)!));
                                    if (context.mounted) showMessage(context, 'Liste bağlantısı kopyalandı.');
                                  },
                                ),
                              ),
                            // A button fills the width it is offered; IntrinsicWidth keeps these compact, side by side.
                            IntrinsicWidth(
                              child: CmButton(
                                label: 'Düzenle',
                                icon: AppIcons.edit,
                                variant: ButtonVariant.secondary,
                                size: ButtonSize.sm,
                                onPressed: () => showListEditor(context, existing: l),
                              ),
                            ),
                            IntrinsicWidth(
                              child: CmButton(
                                label: 'Sil',
                                icon: AppIcons.delete,
                                variant: ButtonVariant.ghost,
                                size: ButtonSize.sm,
                                tint: Cm.alert,
                                onPressed: () => _delete(context, l),
                              ),
                            ),
                          ],
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(height: 24),
                  PagedSection<ListItem>(
                    initial: d.items,
                    fetch: (page) async => (await app.api.listDetail(id, page: page)).items,
                    keyOf: (item) => item.media.id,
                    empty: (context) => EmptyState(
                      icon: AppIcons.list,
                      title: 'Bu liste henüz boş',
                      body: 'Bir yapımın detayında “Listeye ekle”ye dokunarak buraya ekleyebilirsin.',
                      action: CmButton(label: 'Keşfet’e git', icon: AppIcons.discover(), onPressed: () => context.go('/discover')),
                    ),
                    itemBuilder: (context, item) => Padding(
                      padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, 12),
                      child: Pressable(
                        onTap: () => openMedia(context, item.media.id),
                        semanticLabel: '${item.media.title}, ${formatMeta(item.media)}',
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
                            leading: PosterThumb(item.media.posterSmallUrl, width: 68),
                            content: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  item.media.title,
                                  style: CmType.display(21, color: c.fg, weight: FontWeight.w600).copyWith(height: 1.1),
                                  maxLines: 2,
                                ),
                                const SizedBox(height: 4),
                                Text(formatMeta(item.media), style: CmType.meta(c.fgMuted, size: 12.5)),
                                const SizedBox(height: 6),
                                Wrap(
                                  spacing: 8,
                                  runSpacing: 6,
                                  crossAxisAlignment: WrapCrossAlignment.center,
                                  children: [
                                    if (item.media.rating != null) RatingBadge(item.media.rating!.value, size: 12.5),
                                    if (item.matchPercent != null) MatchBadge(item.matchPercent!, onPage: true, compact: true),
                                  ],
                                ),
                                const SizedBox(height: 4),
                                Text('${relativeTime(item.addedAt)} eklendi', style: CmType.meta(c.fgSubtle, size: 12)),
                                const SizedBox(height: 8),
                                CmButton(
                                  label: 'Listeden çıkar',
                                  icon: AppIcons.remove,
                                  variant: ButtonVariant.outline,
                                  size: ButtonSize.sm,
                                  semanticLabel: '${item.media.title}: listeden çıkar',
                                  onPressed: () => _remove(context, d, item),
                                ),
                              ],
                            ),
                          ),
                        ),
                      ),
                    ),
                  ),
                ],
              );
            },
          ),
        ),
      ],
    );
  }
}
