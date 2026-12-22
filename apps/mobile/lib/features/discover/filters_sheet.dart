import 'package:flutter/material.dart';

import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/buttons.dart';
import '../../core/util/text_size.dart';
import '../../core/widgets/page.dart';
import '../../data/models.dart';

/// Mobile filter sheet (web: one "Filtreler · n" button opening a bottom sheet with the same fields).
Future<CatalogQuery?> showFilters(BuildContext context, CatalogQuery query, List<String> genres) => showCmSheet<CatalogQuery>(
  context,
  title: 'Filtreler',
  selfScrolling: true,
  builder: (_) => _Filters(query: query, genres: genres),
);

class _Filters extends StatefulWidget {
  const _Filters({required this.query, required this.genres});
  final CatalogQuery query;
  final List<String> genres;

  @override
  State<_Filters> createState() => _FiltersState();
}

class _FiltersState extends State<_Filters> {
  late CatalogQuery _q = widget.query;

  Widget _group(String title, List<Widget> children) => Padding(
    padding: const EdgeInsets.only(bottom: 22),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Semantics(header: true, child: Text(title, style: CmType.label(context.cm.fgMuted, size: 13))),
        const SizedBox(height: 10),
        Wrap(spacing: 8, runSpacing: 8, children: children),
      ],
    ),
  );

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final clear = CmButton(
      label: 'Temizle',
      variant: ButtonVariant.outline,
      expand: true,
      onPressed: () => setState(() => _q = CatalogQuery(type: _q.type, sort: _q.sort, personId: _q.personId, personName: _q.personName)),
    );
    final apply = CmButton(label: 'Uygula', expand: true, onPressed: () => Navigator.pop(context, _q));
    // The groups scroll; the actions stay pinned at the bottom so "Uygula" is always in reach, even on small phones.
    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Flexible(
          child: SingleChildScrollView(
            padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                _group('Türler', [
                  for (final g in widget.genres)
                    PillChip(
                      label: g,
                      selected: _q.genres.contains(g),
                      onTap: () =>
                          setState(() => _q = _q.copyWith(genres: _q.genres.contains(g) ? ({..._q.genres}..remove(g)) : {..._q.genres, g})),
                    ),
                ]),
                _group('Dönem', [
                  for (final d in const [2020, 2010, 2000, 1990])
                    PillChip(
                      label: '$d+',
                      selected: _q.yearFrom == d,
                      onTap: () => setState(() => _q = _q.copyWith(yearFrom: () => _q.yearFrom == d ? null : d)),
                    ),
                ]),
                _group('Puan', [
                  for (final r in const [7.0, 7.5, 8.0])
                    PillChip(
                      label: '${r.toStringAsFixed(r % 1 == 0 ? 0 : 1)} ve üzeri',
                      selected: _q.minRating == r,
                      onTap: () => setState(() => _q = _q.copyWith(minRating: () => _q.minRating == r ? null : r)),
                    ),
                ]),
                // The API compares every title's runtime (a series' episode length too), as the web's "Süre".
                _group('Süre', [
                  for (final (m, label) in const [(90, '90 dk veya kısa'), (120, '2 saate kadar')])
                    PillChip(
                      label: label,
                      selected: _q.maxRuntime == m,
                      onTap: () => setState(() => _q = _q.copyWith(maxRuntime: () => _q.maxRuntime == m ? null : m)),
                    ),
                ]),
              ],
            ),
          ),
        ),
        Container(
          padding: EdgeInsets.fromLTRB(Space.gutter, 12, Space.gutter, MediaQuery.paddingOf(context).bottom + 16),
          decoration: BoxDecoration(
            border: Border(top: BorderSide(color: c.line)),
          ),
          // Side by side; stacked at accessibility sizes so neither label breaks inside a word.
          child: isAccessibilityText(context)
              ? Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [apply, const SizedBox(height: 8), clear])
              : Row(
                  children: [
                    Expanded(child: clear),
                    const SizedBox(width: 10),
                    Expanded(flex: 2, child: apply),
                  ],
                ),
        ),
      ],
    );
  }
}
