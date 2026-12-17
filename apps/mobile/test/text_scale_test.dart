import 'package:cinematch_mobile/core/theme/typography.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

/// Display headings: full text size, unless a single word would be wider than the line (no fixed cap).
void main() {
  Future<TextScaler> scalerFor(WidgetTester tester, String text, {double scale = 3.1, double width = 375}) async {
    late TextScaler result;
    await tester.pumpWidget(
      MediaQuery(
        data: MediaQueryData(size: Size(width, 800), textScaler: TextScaler.linear(scale)),
        child: Builder(
          builder: (context) {
            result = wordFitScaler(context, [(text, const TextStyle(fontSize: 30))]);
            return const SizedBox();
          },
        ),
      ),
    );
    return result;
  }

  testWidgets('words that fit keep the full text size', (tester) async {
    // Test font: every glyph is 1 em. "kadar" at 30 pt × 2 = 300 pt fits a 335 pt line.
    expect((await scalerFor(tester, 'Ne kadar', scale: 2)).scale(10), closeTo(20, 0.01));
  });

  testWidgets('a word wider than the line sets the size at which it just fits', (tester) async {
    // Test font: 11 glyphs × 30 pt × s must fit the 335 pt line (s ≈ 1.0), well under the full 3.1×.
    final s = (await scalerFor(tester, 'Oppenheimer')).scale(1);
    expect(11 * 30 * s, lessThanOrEqualTo(335));
    expect(11 * 30 * s, greaterThan(335 * 0.95));
  });

  testWidgets('never smaller than the default size', (tester) async {
    expect((await scalerFor(tester, 'Çokuzunbirkelimedenoluşanbaşlık')).scale(1), 1);
  });
}
