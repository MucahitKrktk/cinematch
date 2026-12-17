import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/app_icons.dart';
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

/// A cast or crew member: portrait, what they do, biography, and their titles in the catalog.
class PersonScreen extends StatelessWidget {
  const PersonScreen({super.key, required this.id});
  final String id;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return CmPage(
      title: 'Kişi',
      slivers: [
        SliverToBoxAdapter(
          child: Loader<PersonDetail>(
            reloadKey: id,
            load: () => app.api.person(id),
            errorTitle: 'Bu sayfa açılamadı',
            loading: const _PersonSkeleton(),
            builder: (context, p, _) => Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Gutter(child: _Header(person: p)),
                const SizedBox(height: Space.section),
                _Titles(person: p),
                SizedBox(height: bottomClearance(context, 32)),
              ],
            ),
          ),
        ),
      ],
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.person});
  final PersonDetail person;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final p = person;
    final facts = [lifeLine(p.birthday, p.deathday), p.placeOfBirth].whereType<String>().join(' · ');
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          width: 132,
          height: 198,
          decoration: BoxDecoration(
            color: c.surface,
            borderRadius: BorderRadius.circular(14),
            border: Border.all(color: c.lineStrong),
          ),
          clipBehavior: Clip.antiAlias,
          child: p.profileUrl != null ? Artwork(p.profileUrl) : Center(child: Avatar(p.name, size: 72)),
        ),
        const SizedBox(height: 20),
        if (p.roles.isNotEmpty) ...[Eyebrow(p.roles.map((r) => r.label).join(' · ')), const SizedBox(height: 8)],
        Semantics(
          header: true,
          child: DisplayHeading(
            p.name,
            style: CmType.display(36, color: c.fg, weight: FontWeight.w600),
          ),
        ),
        if (facts.isNotEmpty) ...[const SizedBox(height: 8), Text(facts, style: CmType.meta(c.fgMuted, size: 14))],
        const SizedBox(height: 16),
        _Biography(person: p),
      ],
    );
  }
}

class _Biography extends StatefulWidget {
  const _Biography({required this.person});
  final PersonDetail person;

  @override
  State<_Biography> createState() => _BiographyState();
}

class _BiographyState extends State<_Biography> {
  bool _open = false;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final p = widget.person;
    final bio = p.biography;
    if (bio == null) {
      return Text(
        p.isSample
            ? 'Prototip: biyografi gerçek API bağlandığında gelir.'
            : p.profileComplete
            ? 'Bu kişi için henüz bir biyografi yok.'
            : 'Biyografi şu an alınamadı; yapımları aşağıda.',
        style: CmType.body(c.fgMuted, size: 15),
      );
    }
    final long = bio.length > 320;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        if (p.biographyLanguage != null && p.biographyLanguage != 'tr') ...[
          Text('Türkçe biyografi yok; özgün metin gösteriliyor.', style: CmType.meta(c.fgSubtle)),
          const SizedBox(height: 8),
        ],
        Text(
          bio,
          style: CmType.body(c.fg, size: 16, height: 1.6),
          maxLines: _open || !long ? null : 6,
          overflow: _open || !long ? null : TextOverflow.ellipsis,
        ),
        if (long)
          Pressable(
            onTap: () => setState(() => _open = !_open),
            semanticLabel: _open ? 'Biyografiyi kısalt' : 'Biyografinin devamını oku',
            excludeChildSemantics: true,
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: 12),
              child: Text(
                _open ? 'Daha az göster' : 'Devamını oku',
                style: CmType.label(c.fg, size: 14, weight: FontWeight.w600).copyWith(decoration: TextDecoration.underline),
              ),
            ),
          ),
      ],
    );
  }
}

/// The first page of the person's titles; the rest (with every filter) lives in Keşfet.
class _Titles extends StatelessWidget {
  const _Titles({required this.person});
  final PersonDetail person;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final c = context.cm;
    final discover = Uri(path: '/discover', queryParameters: {'person': person.id, 'personName': person.name}).toString();
    return Gutter(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Semantics(
            header: true,
            child: Text(person.titleCount > 0 ? 'Yapımları · ${person.titleCount}' : 'Yapımları', style: CmType.section(c.fg)),
          ),
          const SizedBox(height: Space.headerGap),
          Loader<CatalogPage>(
            reloadKey: (person.id, app.revision),
            load: () => app.api.catalog(CatalogQuery(personId: person.id, personName: person.name)),
            loading: const Row(
              children: [
                Expanded(child: Skeleton(aspectRatio: 2 / 3)),
                SizedBox(width: Space.cardGap),
                Expanded(child: Skeleton(aspectRatio: 2 / 3)),
              ],
            ),
            builder: (context, page, _) {
              if (page.items.isEmpty) {
                return const EmptyState(margin: EdgeInsets.zero, title: 'Katalogda bu kişinin yapımı yok');
              }
              return Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  GridView.builder(
                    shrinkWrap: true,
                    physics: const NeverScrollableScrollPhysics(),
                    padding: EdgeInsets.zero,
                    gridDelegate: SliverGridDelegateWithFixedCrossAxisCount(
                      crossAxisCount: 2,
                      mainAxisSpacing: 22,
                      crossAxisSpacing: Space.cardGap,
                      // Poster 2:3 plus two text lines; grows with the text scale so titles never clip (as in Keşfet).
                      mainAxisExtent:
                          (MediaQuery.sizeOf(context).width - Space.gutter * 2 - Space.cardGap) / 2 * 1.5 +
                          10 +
                          MediaQuery.textScalerOf(context).scale(64),
                    ),
                    itemCount: page.items.length,
                    itemBuilder: (_, i) => PosterCard(media: page.items[i].media, matchPercent: page.items[i].match.percent),
                  ),
                  if (page.hasMore) ...[
                    const SizedBox(height: 22),
                    CmButton(
                      label: 'Tümünü Keşfet’te gör',
                      icon: AppIcons.filters,
                      variant: ButtonVariant.outline,
                      expand: true,
                      onPressed: () => context.go(discover),
                    ),
                  ],
                ],
              );
            },
          ),
        ],
      ),
    );
  }
}

class _PersonSkeleton extends StatelessWidget {
  const _PersonSkeleton();

  @override
  Widget build(BuildContext context) => const Gutter(
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Skeleton(width: 132, height: 198, radius: 14),
        SizedBox(height: 20),
        Skeleton(width: 120, height: 12, radius: 6),
        SizedBox(height: 14),
        Skeleton(width: 240, height: 34, radius: 8),
        SizedBox(height: 18),
        Skeleton(height: 96),
      ],
    ),
  );
}
