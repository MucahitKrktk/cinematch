import 'package:flutter/material.dart';

import '../../app/app_state.dart';
import '../../core/theme/app_icons.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/api.dart';
import '../../data/models.dart';

const _memberReasons = ['Hakaret ya da taciz', 'Spam ya da reklam', 'Başka bir sorun'];
const _reviewReasons = ['Spoiler işaretlenmemiş', ..._memberReasons];

/// Asks why a review is not acceptable and files the report; its author can be blocked from the same sheet.
Future<void> reportReview(BuildContext context, Review review) async {
  final answer = await _askReason(context, 'Yorumu bildir', _reviewReasons, blockName: review.authorName);
  if (answer == null || !context.mounted) return;
  if (answer == _block) return blockMember(context, review.authorId, review.authorName);
  await _file(context, (api) => api.reportReview(review.id, answer));
}

Future<void> reportMember(BuildContext context, String id) async {
  final reason = await _askReason(context, 'Üyeyi bildir', _memberReasons);
  if (reason == null || !context.mounted) return;
  await _file(context, (api) => api.reportMember(id, reason));
}

/// Confirms and blocks. Every open list reloads afterwards, so the member's content disappears at once.
Future<void> blockMember(BuildContext context, String id, String name) async {
  final ok = await confirm(
    context,
    title: '$name engellensin mi?',
    body:
        'Birbirinizin yorumlarını, listelerini ve profilini göremezsiniz; aranızdaki takipler kalkar. '
        'Karşı tarafa bildirilmez. Engeli Ayarlar’dan kaldırabilirsin.',
    action: 'Engelle',
    destructive: true,
  );
  if (!ok || !context.mounted) return;
  try {
    await AppScope.read(context).mutate((api) => api.blockUser(id));
    if (context.mounted) showMessage(context, '$name engellendi.');
  } catch (e) {
    if (context.mounted) showError(context, e);
  }
}

const _block = '#block';

Future<String?> _askReason(BuildContext context, String title, List<String> reasons, {String? blockName}) => showCmSheet<String>(
  context,
  title: title,
  subtitle: 'Neden uygun değil? Bildirimini 24 saat içinde inceleriz.',
  builder: (sheet) => Column(
    children: [
      for (final (label, value) in [for (final r in reasons) (r, r), if (blockName != null) ('$blockName adlı üyeyi engelle', _block)])
        Pressable(
          onTap: () => Navigator.pop(sheet, value),
          semanticLabel: label,
          excludeChildSemantics: true,
          child: Container(
            width: double.infinity,
            padding: const EdgeInsets.symmetric(vertical: 16),
            decoration: BoxDecoration(
              border: Border(bottom: BorderSide(color: sheet.cm.line)),
            ),
            child: Text(label, style: CmType.label(value == _block ? Cm.alert : sheet.cm.fg, size: 15.5)),
          ),
        ),
    ],
  ),
);

Future<void> _file(BuildContext context, Future<void> Function(CineMatchApi api) send) async {
  try {
    await AppScope.read(context).mutate(send);
    if (context.mounted) showMessage(context, 'Teşekkürler, bildirimin alındı.');
  } catch (e) {
    if (context.mounted) showError(context, e);
  }
}

class UnblockButton extends StatefulWidget {
  const UnblockButton({super.key, required this.id, required this.name});
  final String id;
  final String name;

  @override
  State<UnblockButton> createState() => _UnblockButtonState();
}

class _UnblockButtonState extends State<UnblockButton> {
  bool _busy = false;

  Future<void> _unblock() async {
    setState(() => _busy = true);
    try {
      await AppScope.read(context).mutate((api) => api.unblockUser(widget.id));
      if (mounted) showMessage(context, '${widget.name} engeli kaldırıldı.');
    } catch (e) {
      if (mounted) showError(context, e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => CmButton(
    label: 'Engeli kaldır',
    variant: ButtonVariant.outline,
    size: ButtonSize.sm,
    semanticLabel: '${widget.name} engelini kaldır',
    onPressed: _busy ? null : _unblock,
  );
}

/// Ayarlar › Engellenen üyeler.
class BlockedScreen extends StatelessWidget {
  const BlockedScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return CmPage(
      title: 'Engellenen üyeler',
      slivers: [
        const SliverToBoxAdapter(
          child: Gutter(
            bottom: 22,
            child: EditorialHeader(title: 'Engellenen', accent: 'üyeler'),
          ),
        ),
        SliverToBoxAdapter(
          child: Loader<List<BlockedUser>>(
            reloadKey: app.revision,
            load: () => app.api.blockedUsers(),
            errorTitle: 'Liste açılamadı',
            builder: (context, users, _) => users.isEmpty
                ? EmptyState(
                    title: 'Kimseyi engellemedin',
                    body: 'Bir üyeyi profilinden ya da yorumundan engelleyebilirsin.',
                    icon: AppIcons.people,
                  )
                : Column(
                    children: [
                      for (final u in users)
                        Gutter(
                          bottom: 12,
                          child: Row(
                            children: [
                              Avatar(u.displayName, size: 40),
                              const SizedBox(width: 12),
                              Expanded(child: Text(u.displayName, style: CmType.label(context.cm.fg, size: 15))),
                              const SizedBox(width: 12),
                              UnblockButton(id: u.id, name: u.displayName),
                            ],
                          ),
                        ),
                    ],
                  ),
          ),
        ),
      ],
    );
  }
}
