import 'dart:math' as math;

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/util/format.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/forms.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../data/models.dart';
import '../../core/theme/app_icons.dart';

/// "Listelerim" inside the Library tab.
class ListsTab extends StatelessWidget {
  const ListsTab({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return Loader<List<ListSummary>>(
      reloadKey: app.revision,
      load: app.api.lists,
      loading: const Padding(padding: EdgeInsets.all(Space.gutter), child: Skeleton(height: 220)),
      builder: (context, lists, _) {
        if (lists.isEmpty) return const Padding(padding: EdgeInsets.only(top: 20), child: _EmptyLists());
        return Padding(
          padding: const EdgeInsets.fromLTRB(Space.gutter, 18, Space.gutter, 0),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              AdaptiveRow(
                content: Text('${lists.length} liste', style: CmType.meta(context.cm.fgMuted, size: 14)),
                trailing: CmButton(label: 'Yeni liste', icon: AppIcons.add, size: ButtonSize.sm, onPressed: () => showListEditor(context)),
              ),
              const SizedBox(height: 16),
              for (final l in lists)
                Padding(
                  padding: const EdgeInsets.only(bottom: 18),
                  child: ListCard(list: l),
                ),
            ],
          ),
        );
      },
    );
  }
}

class ListCard extends StatelessWidget {
  const ListCard({super.key, required this.list});
  final ListSummary list;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Pressable(
      onTap: () => context.push('/library/lists/${list.id}'),
      semanticLabel: '${list.name}, ${list.itemCount} yapım, ${relativeTime(list.updatedAt)} güncellendi',
      excludeChildSemantics: true,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          AspectRatio(aspectRatio: 2.2, child: ListCover(posters: list.previewPosters)),
          const SizedBox(height: 10),
          Text(
            list.name,
            style: CmType.display(23, color: c.fg, weight: FontWeight.w600),
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
          ),
          if (list.description != null) ...[
            const SizedBox(height: 2),
            Text(list.description!, style: CmType.body(c.fgMuted, size: 14, height: 1.4), maxLines: 2, overflow: TextOverflow.ellipsis),
          ],
          const SizedBox(height: 4),
          Text('${list.itemCount} yapım · ${relativeTime(list.updatedAt)} güncellendi', style: CmType.meta(c.fgSubtle, size: 12.5)),
        ],
      ),
    );
  }
}

/// The first four posters side by side; an empty list shows a quiet icon.
class ListCover extends StatelessWidget {
  const ListCover({super.key, required this.posters});
  final List<String> posters;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Container(
      decoration: BoxDecoration(
        color: c.surface,
        borderRadius: BorderRadius.circular(Radii.card),
        border: Border.all(color: c.line),
      ),
      clipBehavior: Clip.antiAlias,
      child: posters.isEmpty
          ? Center(child: Icon(AppIcons.list, size: 26, color: c.fgSubtle))
          : Row(
              children: [
                for (var i = 0; i < 4; i++)
                  Expanded(
                    child: Container(
                      decoration: BoxDecoration(
                        border: i == 0 ? null : Border(left: BorderSide(color: c.canvas, width: 2)),
                      ),
                      child: i < posters.length ? Artwork(posters[i], cacheWidth: 220) : ColoredBox(color: c.surfaceRaised),
                    ),
                  ),
              ],
            ),
    );
  }
}

class _EmptyLists extends StatelessWidget {
  const _EmptyLists();

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
      child: CustomPaint(
        painter: DashedBorderPainter(color: c.lineStrong),
        child: Padding(
          padding: const EdgeInsets.fromLTRB(20, 30, 20, 26),
          child: Column(
            children: [
              ExcludeSemantics(
                child: SizedBox(
                  height: 92,
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: [
                      for (final angle in const [-8.0, 0.0, 8.0])
                        Transform.rotate(
                          angle: angle * math.pi / 180,
                          child: Container(
                            width: 52,
                            height: 78,
                            margin: const EdgeInsets.symmetric(horizontal: 4),
                            decoration: BoxDecoration(
                              color: c.surface,
                              borderRadius: BorderRadius.circular(7),
                              border: Border.all(color: c.lineStrong),
                            ),
                          ),
                        ),
                    ],
                  ),
                ),
              ),
              const SizedBox(height: 14),
              Text(
                'İlk listeni oluştur',
                style: CmType.display(26, color: c.fg),
                textAlign: TextAlign.center,
              ),
              const SizedBox(height: 6),
              Text(
                'Bir ruh hali, bir arkadaş ya da bir hafta sonu için yapımları bir araya getir.',
                style: CmType.body(c.fgMuted, size: 14.5),
                textAlign: TextAlign.center,
              ),
              const SizedBox(height: 18),
              CmButton(label: 'Yeni liste', icon: AppIcons.add, onPressed: () => showListEditor(context)),
              const SizedBox(height: 16),
              Wrap(
                alignment: WrapAlignment.center,
                spacing: 8,
                runSpacing: 8,
                children: [
                  for (final s in const ['Hafta sonu maratonu', 'Aileyle izlemelik', 'Yağmurlu akşamlar'])
                    PillChip(
                      label: s,
                      onTap: () => showListEditor(context, suggestedName: s),
                    ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}

/// Create or edit a list. Returns the saved list.
Future<ListSummary?> showListEditor(BuildContext context, {ListSummary? existing, String? suggestedName}) => showCmSheet<ListSummary>(
  context,
  title: existing == null ? 'Yeni liste' : 'Listeyi düzenle',
  builder: (_) => _ListEditor(existing: existing, suggestedName: suggestedName, host: context),
);

class _ListEditor extends StatefulWidget {
  const _ListEditor({this.existing, this.suggestedName, required this.host});
  final ListSummary? existing;
  final String? suggestedName;
  final BuildContext host;

  @override
  State<_ListEditor> createState() => _ListEditorState();
}

class _ListEditorState extends State<_ListEditor> {
  late final _name = TextEditingController(text: widget.existing?.name ?? widget.suggestedName ?? '');
  late final _description = TextEditingController(text: widget.existing?.description ?? '');
  late bool _isPublic = widget.existing?.isPublic ?? false;
  String? _error;
  bool _busy = false;

  @override
  void dispose() {
    _name.dispose();
    _description.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    if (_name.text.trim().isEmpty) {
      setState(() => _error = 'Listeye bir ad ver.');
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final app = AppScope.read(context);
      final saved = await app.mutate(
        (api) => widget.existing == null
            ? api.createList(_name.text, _description.text, isPublic: _isPublic)
            : api.updateList(widget.existing!.id, _name.text, _description.text, isPublic: _isPublic),
      );
      if (!mounted) return;
      Navigator.pop(context, saved);
      if (widget.host.mounted) showMessage(widget.host, widget.existing == null ? '“${saved.name}” oluşturuldu.' : 'Liste güncellendi.');
    } catch (e) {
      setState(() {
        _busy = false;
        _error = errorMessage(e);
      });
    }
  }

  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      CmTextField(
        label: 'Ad',
        controller: _name,
        autofocus: widget.existing == null,
        maxLength: LimitsLists.name,
        textCapitalization: TextCapitalization.sentences,
        textInputAction: TextInputAction.next,
        error: _error,
        hint: 'Örn. Hafta sonu maratonu',
      ),
      const SizedBox(height: 16),
      CmTextField(
        label: 'Açıklama (isteğe bağlı)',
        controller: _description,
        maxLength: LimitsLists.description,
        maxLines: 4,
        minLines: 2,
        textCapitalization: TextCapitalization.sentences,
        helper: 'En fazla ${LimitsLists.description} karakter.',
      ),
      const SizedBox(height: 16),
      MergeSemantics(
        child: Row(
          children: [
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text('Bağlantıyla paylaş', style: CmType.label(context.cm.fg, size: 15)),
                  const SizedBox(height: 2),
                  Text(
                    _isPublic
                        ? 'Bağlantıyı bilen herkes listeyi ve adını görebilir; yalnızca sen düzenleyebilirsin.'
                        : 'Kapalıyken liste yalnızca sana görünür.',
                    style: CmType.meta(context.cm.fgMuted, size: 12.5),
                  ),
                ],
              ),
            ),
            const SizedBox(width: 12),
            Switch.adaptive(value: _isPublic, activeTrackColor: Cm.cream, onChanged: (v) => setState(() => _isPublic = v)),
          ],
        ),
      ),
      const SizedBox(height: 20),
      CmButton(label: widget.existing == null ? 'Oluştur' : 'Kaydet', busy: _busy, onPressed: _save),
    ],
  );
}
