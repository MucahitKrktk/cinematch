import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/forms.dart';
import '../../core/widgets/media_cards.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../data/models.dart';
import '../../core/theme/app_icons.dart';

/// The member's own lists as a row of folders under "Listem", the first one being the way to a new one.
class ListFolders extends StatelessWidget {
  const ListFolders({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final c = context.cm;
    final width = rowCardWidth(context, 138);
    final cover = width / 1.55;
    return Loader<List<ListSummary>>(
      reloadKey: app.revision,
      load: app.api.lists,
      loading: SizedBox(height: cover + 70),
      builder: (context, lists, _) => Padding(
        padding: const EdgeInsets.symmetric(vertical: 8),
        child: Semantics(
          container: true,
          explicitChildNodes: true,
          label: 'Listelerin',
          child: ScrollRow(
            height: cover + 10 + MediaQuery.textScalerOf(context).scale(42),
            gap: 12,
            itemCount: lists.length + 1,
            itemBuilder: (context, i) => SizedBox(
              width: width,
              child: i == 0
                  ? _folder(
                      context,
                      onTap: () => showListEditor(context),
                      semantics: 'Yeni liste oluştur',
                      cover: DecoratedBox(
                        decoration: BoxDecoration(color: c.overlayActive, borderRadius: BorderRadius.circular(Radii.card)),
                        child: Center(child: Icon(AppIcons.add, size: 26, color: c.fg)),
                      ),
                      name: 'Yeni liste',
                    )
                  : _folder(
                      context,
                      onTap: () => context.push('/library/lists/${lists[i - 1].id}'),
                      semantics: '${lists[i - 1].name} listesi, ${lists[i - 1].itemCount} yapım',
                      cover: ListCover(posters: lists[i - 1].previewPosters),
                      name: lists[i - 1].name,
                      count: lists[i - 1].itemCount,
                    ),
            ),
          ),
        ),
      ),
    );
  }

  Widget _folder(
    BuildContext context, {
    required VoidCallback onTap,
    required String semantics,
    required Widget cover,
    required String name,
    int? count,
  }) {
    final c = context.cm;
    return Pressable(
      onTap: onTap,
      semanticLabel: semantics,
      excludeChildSemantics: true,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          AspectRatio(aspectRatio: 1.55, child: cover),
          const SizedBox(height: 8),
          Text(
            name,
            style: CmType.label(c.fg, size: 14, weight: FontWeight.w600),
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
          ),
          if (count != null) Text('$count yapım', style: CmType.meta(c.fgMuted, size: 12.5), maxLines: 1),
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
            Switch.adaptive(value: _isPublic, activeTrackColor: Cm.like, onChanged: (v) => setState(() => _isPublic = v)),
          ],
        ),
      ),
      const SizedBox(height: 20),
      CmButton(label: widget.existing == null ? 'Oluştur' : 'Kaydet', busy: _busy, onPressed: _save),
    ],
  );
}
