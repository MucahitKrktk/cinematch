import '../auth/guest.dart';
import '../social/safety.dart';

import 'package:flutter/material.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/util/format.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/forms.dart';
import '../../core/widgets/media_cards.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/paging.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import 'detail_screen.dart';
import '../../core/theme/app_icons.dart';

const reviewMaxLength = 5000;

/// "İzleyenler ne düşünüyor?": community rating, the viewer's 1–10 rating, their review and everyone's reviews.
class AudienceSection extends StatelessWidget {
  const AudienceSection({super.key, required this.media});
  final MediaSummary media;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return DetailSection(
      title: 'İzleyenler ne düşünüyor?',
      child: Loader<(CommunitySummary, PageOf<Review>)>(
        reloadKey: (media.id, app.revision),
        load: () async => (await app.api.community(media.id), await app.api.reviews(media.id)),
        loading: const Skeleton(height: 160),
        builder: (context, data, _) {
          final (summary, reviews) = data;
          // The API reports the viewer's own review separately, whichever page it is on.
          final mine = summary.mine ?? reviews.items.where((r) => r.isMine).firstOrNull;
          return Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              _Community(summary: summary),
              const SizedBox(height: 20),
              _MyRating(media: media, mine: mine),
              const SizedBox(height: 24),
              PagedSection<Review>(
                initial: reviews,
                fetch: (page) => app.api.reviews(media.id, page: page),
                keyOf: (r) => r.id,
                // In the middle of the detail page: more reviews only on request.
                autoLoad: false,
                moreLabel: 'Daha fazla yorum',
                footerPadding: const EdgeInsets.symmetric(vertical: 8),
                empty: (context) => EmptyState(
                  margin: EdgeInsets.zero,
                  icon: AppIcons.reviews,
                  title: 'Henüz yorum yok',
                  body: 'İlk düşünceyi sen paylaş.',
                ),
                itemBuilder: (context, r) => _ReviewTile(review: r, media: media),
              ),
            ],
          );
        },
      ),
    );
  }
}

class _Community extends StatelessWidget {
  const _Community({required this.summary});
  final CommunitySummary summary;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final maxCount = summary.distribution.fold<int>(1, (a, b) => b > a ? b : a);
    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: c.surface,
        borderRadius: BorderRadius.circular(Radii.card),
        border: Border.all(color: c.line),
      ),
      child: Row(
        children: [
          Semantics(
            label: summary.average == null
                ? 'Henüz topluluk puanı yok'
                : 'Topluluk puanı ${formatRating(summary.average!)}, ${summary.ratingCount} oy',
            excludeSemantics: true,
            child: SizedBox(
              width: 96,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text('Topluluk puanı', style: CmType.meta(c.fgMuted, size: 12)),
                  const SizedBox(height: 4),
                  Text(
                    summary.average == null ? '—' : formatRating(summary.average!),
                    textScaler: displayScaler(context),

                    style: CmType.display(32, color: c.fg),
                  ),
                  Text('${summary.ratingCount} oy · ${summary.reviewCount} yorum', style: CmType.meta(c.fgMuted, size: 12)),
                ],
              ),
            ),
          ),
          const SizedBox(width: 16),
          Expanded(
            child: ExcludeSemantics(
              child: Column(
                children: [
                  for (var r = 10; r >= 1; r -= 1)
                    if (r.isEven || r == 1)
                      Padding(
                        padding: const EdgeInsets.symmetric(vertical: 2),
                        child: Row(
                          children: [
                            SizedBox(
                              width: 18,
                              child: Text('$r', style: CmType.number(c.fgSubtle, size: 11, weight: FontWeight.w500)),
                            ),
                            Expanded(
                              child: LayoutBuilder(
                                builder: (context, box) {
                                  final n = summary.distribution[r - 1] + (r < 10 && r.isEven ? summary.distribution[r] : 0);
                                  return Align(
                                    alignment: Alignment.centerLeft,
                                    child: Container(
                                      height: 5,
                                      width: box.maxWidth * (n / (maxCount * 2)).clamp(0.02, 1),
                                      decoration: BoxDecoration(
                                        color: c.isDark ? Cm.cream.withValues(alpha: 0.75) : c.emphasis,
                                        borderRadius: BorderRadius.circular(3),
                                      ),
                                    ),
                                  );
                                },
                              ),
                            ),
                          ],
                        ),
                      ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _MyRating extends StatelessWidget {
  const _MyRating({required this.media, required this.mine});
  final MediaSummary media;
  final Review? mine;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final rating = app.stateOf(media.id).rating;
    return Wrap(
      spacing: 10,
      runSpacing: 10,
      children: [
        CmButton(
          label: rating == null ? 'Puan ver' : 'Puanın: $rating/10',
          icon: rating == null ? AppIcons.star : AppIcons.starOn,
          variant: ButtonVariant.outline,
          tint: rating == null ? null : Cm.star,
          onPressed: () {
            if (ensureMember(context, SignInReason.review)) showRatingSheet(context, media);
          },
        ),
        CmButton(
          label: mine == null ? 'Yorum yaz' : 'Yorumunu düzenle',
          icon: AppIcons.compose,
          variant: ButtonVariant.outline,
          onPressed: () {
            if (ensureMember(context, SignInReason.review)) showReviewSheet(context, media, mine);
          },
        ),
      ],
    );
  }
}

/// 1–10 rating in a sheet: large tap targets instead of ten tiny stars.
Future<void> showRatingSheet(BuildContext context, MediaSummary media) {
  final app = AppScope.read(context);
  final current = app.stateOf(media.id).rating;
  return showCmSheet(
    context,
    title: 'Puanın',
    subtitle: '${media.title} için 1 ile 10 arasında bir puan seç. Puan vermek “izledim” olarak da işaretler.',
    builder: (sheet) {
      final c = sheet.cm;
      Future<void> pick(int? value) async {
        Navigator.pop(sheet);
        try {
          await app.rate(media.id, value);
          if (context.mounted) showMessage(context, value == null ? 'Puanın kaldırıldı.' : '$value/10 puan verdin.');
        } catch (e) {
          if (context.mounted) showError(context, e);
        }
      }

      return Column(
        children: [
          GridView.count(
            crossAxisCount: 5,
            shrinkWrap: true,
            physics: const NeverScrollableScrollPhysics(),
            mainAxisSpacing: 10,
            crossAxisSpacing: 10,
            children: [
              for (var i = 1; i <= 10; i++)
                Pressable(
                  onTap: () => pick(i),
                  semanticLabel: '$i puan ver',
                  selected: current == i,
                  excludeChildSemantics: true,
                  haptic: true,
                  child: Container(
                    alignment: Alignment.center,
                    decoration: BoxDecoration(
                      color: current == i ? Cm.star.withValues(alpha: 0.18) : c.surface,
                      borderRadius: BorderRadius.circular(Radii.control),
                      border: Border.all(color: current == i ? Cm.star : c.lineStrong),
                    ),
                    child: Text('$i', style: CmType.display(22, color: c.fg)),
                  ),
                ),
            ],
          ),
          if (current != null) ...[
            const SizedBox(height: 16),
            CmButton(label: 'Puanımı kaldır', variant: ButtonVariant.ghost, onPressed: () => pick(null)),
          ],
        ],
      );
    },
  );
}

Future<void> showReviewSheet(BuildContext context, MediaSummary media, Review? existing) {
  return showCmSheet(
    context,
    title: existing == null ? 'Yorum yaz' : 'Yorumunu düzenle',
    subtitle: media.title,
    builder: (_) => _ReviewForm(media: media, existing: existing, host: context),
  );
}

class _ReviewForm extends StatefulWidget {
  const _ReviewForm({required this.media, required this.existing, required this.host});
  final MediaSummary media;
  final Review? existing;
  final BuildContext host;

  @override
  State<_ReviewForm> createState() => _ReviewFormState();
}

class _ReviewFormState extends State<_ReviewForm> {
  late final _body = TextEditingController(text: widget.existing?.body ?? '');
  late bool _spoilers = widget.existing?.containsSpoilers ?? false;
  String? _error;
  bool _busy = false;

  @override
  void dispose() {
    _body.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    final text = _body.text.trim();
    if (text.length < 2) {
      setState(() => _error = 'Birkaç kelime yaz.');
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await AppScope.read(context).mutate((api) => api.saveReview(widget.media.id, text, _spoilers));
      if (!mounted) return;
      Navigator.pop(context);
      if (widget.host.mounted) showMessage(widget.host, widget.existing == null ? 'Yorumun gönderildi.' : 'Yorumun güncellendi.');
    } catch (e) {
      setState(() {
        _busy = false;
        _error = errorMessage(e);
      });
    }
  }

  Future<void> _delete() async {
    final ok = await confirm(context, title: 'Yorum silinsin mi?', body: 'Bu işlem geri alınamaz.', action: 'Sil', destructive: true);
    if (!ok || !mounted) return;
    try {
      await AppScope.read(context).mutate((api) => api.deleteReview(widget.media.id));
      if (mounted) Navigator.pop(context);
      if (widget.host.mounted) showMessage(widget.host, 'Yorumun silindi.');
    } catch (e) {
      if (mounted) setState(() => _error = errorMessage(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        CmTextField(
          label: 'Yorumun',
          controller: _body,
          hint: 'Neyi sevdin, neyi sevmedin?',
          maxLines: 8,
          minLines: 5,
          maxLength: reviewMaxLength,
          autofocus: widget.existing == null,
          textCapitalization: TextCapitalization.sentences,
          error: _error,
          helper: 'En fazla $reviewMaxLength karakter.',
          keyboardType: TextInputType.multiline,
        ),
        const SizedBox(height: 12),
        MergeSemantics(
          child: Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text('Spoiler içeriyor', style: CmType.label(c.fg, size: 15)),
                    Text('Diğer üyeler dokunana kadar gizli kalır.', style: CmType.meta(c.fgMuted)),
                  ],
                ),
              ),
              Switch.adaptive(value: _spoilers, activeTrackColor: Cm.cream, onChanged: (v) => setState(() => _spoilers = v)),
            ],
          ),
        ),
        const SizedBox(height: 20),
        CmButton(label: widget.existing == null ? 'Yorumu gönder' : 'Güncelle', expand: true, busy: _busy, onPressed: _save),
        if (widget.existing != null) ...[
          const SizedBox(height: 8),
          CmButton(label: 'Yorumu sil', variant: ButtonVariant.ghost, tint: Cm.alert, expand: true, onPressed: _delete),
        ],
      ],
    );
  }
}

class _ReviewTile extends StatefulWidget {
  const _ReviewTile({required this.review, required this.media});
  final Review review;
  final MediaSummary media;

  @override
  State<_ReviewTile> createState() => _ReviewTileState();
}

class _ReviewTileState extends State<_ReviewTile> {
  late bool _revealed = !(widget.review.containsSpoilers || widget.review.spoilerSuspected) || widget.review.isMine;
  bool _clearing = false;

  /// The author says it is not a spoiler: it counts for this review only.
  Future<void> _clearSuspicion() async {
    setState(() => _clearing = true);
    try {
      await AppScope.read(context).mutate((api) => api.saveReview(widget.media.id, widget.review.body, false, notSpoiler: true));
    } catch (e) {
      if (mounted) showMessage(context, errorMessage(e));
    } finally {
      if (mounted) setState(() => _clearing = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final r = widget.review;
    return Container(
      margin: const EdgeInsets.only(bottom: 12),
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: c.surface.withValues(alpha: r.isMine ? 1 : 0.6),
        borderRadius: BorderRadius.circular(Radii.card),
        border: Border.all(color: r.isMine ? c.lineStrong : c.line),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Pressable(
                onTap: r.isMine ? null : () => openMember(context, r.authorId),
                semanticLabel: r.isMine ? null : '${r.authorName} profilini aç',
                excludeChildSemantics: !r.isMine,
                child: Row(
                  children: [
                    Avatar(r.authorName, size: 34),
                    const SizedBox(width: 10),
                    Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          r.isMine ? '${r.authorName} (sen)' : r.authorName,
                          style: CmType.label(c.fg, size: 14, weight: FontWeight.w600),
                        ),
                        Text(
                          [relativeTime(r.createdAt), if (r.isEdited) 'düzenlendi'].join(' · '),
                          style: CmType.meta(c.fgSubtle, size: 12),
                        ),
                      ],
                    ),
                  ],
                ),
              ),
              const Spacer(),
              if (r.rating != null) RatingBadge(r.rating!.toDouble()),
              if (!r.isMine)
                Pressable(
                  onTap: r.viewerReported
                      ? null
                      : () {
                          if (ensureMember(context, SignInReason.review)) reportReview(context, r);
                        },
                  semanticLabel: r.viewerReported ? 'Bildirildi' : 'Yorumu bildir ya da üyeyi engelle',
                  excludeChildSemantics: true,
                  child: SizedBox.square(
                    dimension: 40,
                    child: Icon(r.viewerReported ? AppIcons.flagged : AppIcons.flag, size: 16, color: c.fgSubtle),
                  ),
                ),
            ],
          ),
          const SizedBox(height: 12),
          if (_revealed)
            Text(r.body, style: CmType.body(c.fg, size: 15))
          else
            Pressable(
              onTap: () => setState(() => _revealed = true),
              semanticLabel: '${r.containsSpoilers ? 'Spoiler içeriyor' : 'Spoiler içerebilir'}. Göstermek için dokun.',
              excludeChildSemantics: true,
              child: Container(
                width: double.infinity,
                padding: const EdgeInsets.all(14),
                decoration: BoxDecoration(color: c.surfaceRaised, borderRadius: BorderRadius.circular(8)),
                child: Row(
                  children: [
                    Icon(AppIcons.hidden, size: 16, color: c.fgMuted),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Text(
                        '${r.containsSpoilers ? 'Spoiler içeriyor' : 'Spoiler içerebilir'} — göstermek için dokun',
                        style: CmType.label(c.fgMuted, size: 14),
                      ),
                    ),
                  ],
                ),
              ),
            ),
          if (r.isMine && r.spoilerSuspected) ...[
            const SizedBox(height: 8),
            Text('Spoiler içerebileceği için diğer üyelere gizli gösteriliyor.', style: CmType.meta(c.fgMuted, size: 12.5)),
            CmButton(label: 'Spoiler yok, gizlemeyi kaldır', variant: ButtonVariant.ghost, busy: _clearing, onPressed: _clearSuspicion),
          ],
          if (r.isHidden) ...[
            const SizedBox(height: 8),
            Text(
              'Topluluk kurallarına aykırı bulunduğu için kaldırıldı; yalnızca sen görüyorsun.',
              style: CmType.meta(c.fgMuted, size: 12.5),
            ),
          ],
          if (r.viewerReported) ...[
            const SizedBox(height: 8),
            Text('Bildirdin; ekibimiz inceleyecek.', style: CmType.meta(c.fgSubtle, size: 12)),
          ],
        ],
      ),
    );
  }
}
