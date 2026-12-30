import '../auth/guest.dart';

import 'package:flutter/material.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/forms.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../data/models.dart';
import '../../core/theme/app_icons.dart';

/// "Bir listeme koy": every list with a round check (filled when the title is in it) and a quick "Yeni liste".
Future<void> showAddToList(BuildContext context, MediaSummary media) async {
  if (!ensureMember(context, SignInReason.list)) return;
  await _showPicker(context, media);
}

Future<void> _showPicker(BuildContext context, MediaSummary media) => showCmSheet(
  context,
  title: 'Bir listeme koy',
  subtitle: media.title,
  builder: (_) => _Picker(media: media, host: context),
);

class _Picker extends StatefulWidget {
  const _Picker({required this.media, required this.host});
  final MediaSummary media;
  final BuildContext host;

  @override
  State<_Picker> createState() => _PickerState();
}

class _PickerState extends State<_Picker> {
  List<ListSummary>? _lists;
  final Map<String, bool> _membership = {};
  final Set<String> _pending = {};
  Object? _error;
  bool _creating = false;
  final _name = TextEditingController();
  String? _nameError;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _name.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final lists = await AppScope.read(context).api.lists(membershipFor: widget.media.id);
      if (!mounted) return;
      setState(() {
        _lists = lists;
        _error = null;
        for (final l in lists) {
          _membership[l.id] = l.containsMedia ?? false;
        }
      });
    } catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  Future<void> _toggle(ListSummary list) async {
    if (_pending.contains(list.id)) return;
    final next = !(_membership[list.id] ?? false);
    setState(() {
      _membership[list.id] = next;
      _pending.add(list.id);
    });
    try {
      await AppScope.read(context).mutate((api) => api.setListMembership(list.id, widget.media.id, next));
      if (widget.host.mounted) {
        showMessage(widget.host, next ? '“${list.name}” listesine eklendi.' : '“${list.name}” listesinden çıkarıldı.');
      }
    } catch (e) {
      if (mounted) setState(() => _membership[list.id] = !next);
      if (widget.host.mounted) showError(widget.host, e);
    } finally {
      if (mounted) setState(() => _pending.remove(list.id));
    }
  }

  Future<void> _create() async {
    final name = _name.text.trim();
    if (name.isEmpty) {
      setState(() => _nameError = 'Listeye bir ad ver.');
      return;
    }
    try {
      final app = AppScope.read(context);
      final list = await app.mutate((api) => api.createList(name, null));
      await app.mutate((api) => api.setListMembership(list.id, widget.media.id, true));
      _name.clear();
      setState(() {
        _creating = false;
        _nameError = null;
      });
      await _load();
      if (widget.host.mounted) showMessage(widget.host, '“$name” oluşturuldu ve ${widget.media.title} eklendi.');
    } catch (e) {
      setState(() => _nameError = errorMessage(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    if (_error != null) return ErrorState(error: _error!, onRetry: _load, compact: true);
    final lists = _lists;
    if (lists == null) {
      return const Padding(
        padding: EdgeInsets.all(30),
        child: Center(child: CircularProgressIndicator.adaptive(strokeWidth: 2)),
      );
    }
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (lists.isEmpty && !_creating)
          Padding(
            padding: const EdgeInsets.only(bottom: 12),
            child: Text('Henüz bir listen yok. İlkini şimdi oluştur.', style: CmType.body(c.fgMuted, size: 14.5)),
          ),
        for (final l in lists)
          Pressable(
            onTap: () => _toggle(l),
            semanticLabel: '${l.name}, ${l.itemCount} yapım',
            toggled: _membership[l.id] ?? false,
            excludeChildSemantics: true,
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: 8),
              child: Row(
                children: [
                  Container(
                    width: 40,
                    height: 60,
                    decoration: BoxDecoration(
                      color: c.surface,
                      borderRadius: BorderRadius.circular(6),
                      border: Border.all(color: c.line),
                    ),
                    clipBehavior: Clip.antiAlias,
                    child: l.previewPosters.isEmpty
                        ? Icon(AppIcons.list, size: 16, color: c.fgSubtle)
                        : Artwork(l.previewPosters.first, cacheWidth: 100),
                  ),
                  const SizedBox(width: 14),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          l.name,
                          style: CmType.label(c.fg, size: 15.5, weight: FontWeight.w600),
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                        ),
                        Text('${l.itemCount} yapım', style: CmType.meta(c.fgMuted)),
                      ],
                    ),
                  ),
                  _Check(on: _membership[l.id] ?? false, busy: _pending.contains(l.id)),
                ],
              ),
            ),
          ),
        const SizedBox(height: 14),
        if (_creating) ...[
          CmTextField(
            label: 'Liste adı',
            controller: _name,
            autofocus: true,
            maxLength: LimitsLists.name,
            textInputAction: TextInputAction.done,
            textCapitalization: TextCapitalization.sentences,
            onSubmitted: (_) => _create(),
            error: _nameError,
            hint: 'Örn. Hafta sonu maratonu',
          ),
          const SizedBox(height: 12),
          CmButton(label: 'Oluştur ve ekle', expand: true, onPressed: _create),
        ] else
          CmButton(
            label: 'Yeni liste',
            icon: AppIcons.add,
            variant: ButtonVariant.outline,
            expand: true,
            onPressed: () => setState(() => _creating = true),
          ),
      ],
    );
  }
}

class _Check extends StatelessWidget {
  const _Check({required this.on, required this.busy});
  final bool on;
  final bool busy;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return AnimatedContainer(
      duration: Motion.of(context, Motion.fast),
      width: 28,
      height: 28,
      decoration: BoxDecoration(
        shape: BoxShape.circle,
        color: on ? c.solid : Colors.transparent,
        border: Border.all(color: on ? c.solid : c.lineStrong, width: 1.5),
      ),
      child: busy
          ? Padding(
              padding: const EdgeInsets.all(6),
              child: CircularProgressIndicator.adaptive(strokeWidth: 2, valueColor: AlwaysStoppedAnimation(on ? c.onSolid : c.fg)),
            )
          : (on ? Icon(AppIcons.check, size: 16, color: c.onSolid) : null),
    );
  }
}
