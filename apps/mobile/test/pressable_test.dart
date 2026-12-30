import 'package:cinematch_mobile/core/theme/theme.dart';
import 'package:cinematch_mobile/core/theme/tokens.dart';
import 'package:cinematch_mobile/core/widgets/buttons.dart';
import 'package:cinematch_mobile/core/widgets/page.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

/// The invisible extra touch area of compact controls (Pressable.tapPadding): it must really take taps, never overlap a
/// neighbour's area, and never stop a scroll that starts on it.
void main() {
  Future<List<String>> pumpChips(WidgetTester tester, {ScrollController? scroll}) async {
    final taps = <String>[];
    await tester.pumpWidget(
      MaterialApp(
        theme: buildTheme(CmColors.dark),
        home: Scaffold(
          body: ListView(
            controller: scroll,
            padding: const EdgeInsets.all(20),
            children: [
              Wrap(
                spacing: 8,
                runSpacing: 8,
                children: [
                  for (final g in ['Aksiyon', 'Bilim Kurgu', 'Dram', 'Gerilim', 'Gizem', 'Komedi', 'Macera', 'Müzik'])
                    PillChip(label: g, onTap: () => taps.add(g)),
                ],
              ),
              const SizedBox(height: 2000),
            ],
          ),
        ),
      ),
    );
    return taps;
  }

  Rect visible(WidgetTester tester, String label) =>
      tester.getRect(find.ancestor(of: find.text(label), matching: find.byType(Container)).first);

  testWidgets('a tap just outside the visible chip, inside its touch area, counts', (tester) async {
    final taps = await pumpChips(tester);
    final chip = visible(tester, 'Dram');
    expect(chip.height, 40); // the visible shape is unchanged
    await tester.tapAt(Offset(chip.center.dx, chip.top - 1.5));
    await tester.tapAt(Offset(chip.center.dx, chip.bottom + 1.5));
    expect(taps, ['Dram', 'Dram']);
  });

  testWidgets('the gap between two rows of chips belongs to neither', (tester) async {
    final taps = await pumpChips(tester);
    final first = visible(tester, 'Aksiyon');
    final below = tester.getRect(find.text('Macera'));
    expect(below.top, greaterThan(first.bottom)); // two rows
    final gapY = (first.bottom + 2 + visible(tester, 'Macera').top - 2) / 2; // between the two touch areas
    await tester.tapAt(Offset(first.center.dx, gapY));
    expect(taps, isEmpty);
  });

  testWidgets('a drag that starts on a chip still scrolls the page', (tester) async {
    final scroll = ScrollController();
    final taps = await pumpChips(tester, scroll: scroll);
    final chip = visible(tester, 'Dram');
    await tester.dragFrom(Offset(chip.center.dx, chip.top - 1.5), const Offset(0, -300));
    await tester.pumpAndSettle();
    expect(scroll.offset, greaterThan(200));
    expect(taps, isEmpty);
  });

  testWidgets('sheets: title and text share one left edge; Close sits at the end, level with the title', (tester) async {
    for (final platform in [TargetPlatform.iOS, TargetPlatform.android]) {
      debugDefaultTargetPlatformOverride = platform;
      await tester.pumpWidget(
        MaterialApp(
          theme: buildTheme(CmColors.dark),
          home: Builder(
            builder: (context) => Scaffold(
              body: Center(
                child: TextButton(
                  onPressed: () =>
                      showCmSheet<void>(context, title: 'Filtreler', subtitle: 'Açıklama', builder: (_) => const SizedBox(height: 200)),
                  child: const Text('aç'),
                ),
              ),
            ),
          ),
        ),
      );
      await tester.tap(find.text('aç'));
      await tester.pumpAndSettle();
      final close = tester.getCenter(find.bySemanticsLabel('Kapat'));
      final title = tester.getCenter(find.text('Filtreler'));
      expect(close.dy, moreOrLessEquals(title.dy, epsilon: 1), reason: '$platform');
      expect(close.dx, greaterThan(title.dx), reason: '$platform');
      expect(tester.getTopLeft(find.text('Filtreler')).dx, tester.getTopLeft(find.text('Açıklama')).dx, reason: '$platform');
      Navigator.of(tester.element(find.text('Filtreler'))).pop();
      await tester.pumpAndSettle();
    }
    debugDefaultTargetPlatformOverride = null;
  });
}
