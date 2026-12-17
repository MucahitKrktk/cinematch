import 'package:flutter/material.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/states.dart';
import '../../data/models.dart';
import 'detail_screen.dart';
import '../../core/theme/app_icons.dart';

/// "Nerede izlenir?" grouped by access type. Honest states: nothing invented, sample data is labelled as such.
class AvailabilitySection extends StatelessWidget {
  const AvailabilitySection({super.key, required this.mediaId});
  final String mediaId;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.read(context);
    final c = context.cm;
    return DetailSection(
      title: 'Nerede izlenir?',
      subtitle: 'Türkiye',
      child: Loader<Availability>(
        reloadKey: mediaId,
        load: () => app.api.availability(mediaId),
        loading: const Skeleton(height: 88),
        builder: (context, a, _) {
          final note = a.isSample
              ? 'Prototip: sağlayıcılar örnek veridir. Gerçek liste API bağlandığında TMDB (JustWatch) üzerinden gelecek.'
              : 'Veriler TMDB üzerinden JustWatch tarafından sağlanır.';
          final body = switch (a.status) {
            AvailabilityStatus.available => Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                for (final type in OfferType.values)
                  if (a.offers.any((o) => o.type == type)) ...[
                    Text(type.label, style: CmType.label(c.fgMuted, size: 13)),
                    const SizedBox(height: 8),
                    Wrap(
                      spacing: 8,
                      runSpacing: 8,
                      children: [for (final o in a.offers.where((o) => o.type == type)) _ServiceChip(o.service)],
                    ),
                    const SizedBox(height: 16),
                  ],
              ],
            ),
            AvailabilityStatus.noOffers => _Quiet(icon: AppIcons.series, text: 'Türkiye’de şu an bir platformda bulunamadı.'),
            AvailabilityStatus.unavailable => _Quiet(
              icon: AppIcons.alert,
              text: 'İzleme seçenekleri şu an alınamadı. Biraz sonra tekrar dene.',
            ),
            AvailabilityStatus.notConfigured => _Quiet(icon: AppIcons.info, text: 'İzleme seçenekleri şu an sunulmuyor.'),
          };
          return Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              body,
              Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Padding(
                    padding: const EdgeInsets.only(top: 2),
                    child: Icon(AppIcons.info, size: 14, color: c.fgSubtle),
                  ),
                  const SizedBox(width: 6),
                  Expanded(child: Text(note, style: CmType.meta(c.fgSubtle, size: 12))),
                ],
              ),
            ],
          );
        },
      ),
    );
  }
}

class _ServiceChip extends StatelessWidget {
  const _ServiceChip(this.name);
  final String name;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Container(
      padding: const EdgeInsets.fromLTRB(6, 6, 14, 6),
      decoration: BoxDecoration(
        color: c.surface,
        borderRadius: BorderRadius.circular(Radii.pill),
        border: Border.all(color: c.line),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Container(
            width: 28,
            height: 28,
            alignment: Alignment.center,
            decoration: BoxDecoration(color: c.surfaceRaised, borderRadius: BorderRadius.circular(8)),
            child: Text(name.characters.first, style: CmType.label(c.fg, size: 13, weight: FontWeight.w600)),
          ),
          const SizedBox(width: 9),
          Text(name, style: CmType.label(c.fg, size: 14)),
        ],
      ),
    );
  }
}

class _Quiet extends StatelessWidget {
  const _Quiet({required this.icon, required this.text});
  final IconData icon;
  final String text;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Container(
      width: double.infinity,
      margin: const EdgeInsets.only(bottom: 12),
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: c.surface,
        borderRadius: BorderRadius.circular(Radii.card),
        border: Border.all(color: c.line),
      ),
      child: Row(
        children: [
          Icon(icon, size: 18, color: c.fgMuted),
          const SizedBox(width: 10),
          Expanded(child: Text(text, style: CmType.body(c.fg, size: 14.5))),
        ],
      ),
    );
  }
}
