import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'support.dart';

/// iOS's largest accessibility text size (AX5) scales 17pt body text to 53pt, about 3.1×.
const _ax5 = 3.1;

void main() {
  const phones = {'small': Size(375, 667), 'large': Size(430, 932)};
  const routes = [
    '/home',
    '/discover',
    '/discover?feel=karanlik',
    '/discover/search',
    '/swipe',
    '/library?view=watchlist',
    '/library?view=loved',
    '/library?view=watched',
    '/profile',
    '/profile/settings',
    '/profile/taste',
    '/profile/following',
    '/home/trends',
    '/tonight',
    '/tonight?mood=calm',
  ];

  testWidgets('at the default text size the scrolled bar still shows the page title', (tester) async {
    await pumpApp(tester, at: '/profile/settings');
    await tester.drag(_vertical.first, const Offset(0, -400));
    await settle(tester, 6);
    final barTitle = find.ancestor(of: find.text('Ayarlar'), matching: find.byType(AnimatedOpacity));
    expect(tester.widget<AnimatedOpacity>(barTitle.first).opacity, 1);
  });

  for (final MapEntry(key: phone, value: size) in phones.entries) {
    for (final route in routes) {
      testWidgets('AX5 on a $phone phone lays out without overflow while scrolling: $route', (tester) async {
        final app = await tester.runAsync(signedInState);
        app!.swipeTutorialSeen = true;
        await pumpApp(tester, at: route, size: size, textScale: _ax5, state: app);
        expect(tester.takeException(), isNull);
        await _scrollThrough(tester);
      });
    }

    for (final title in ['Blade Runner 2049', 'Severance']) {
      testWidgets('AX5 on a $phone phone lays out without overflow: detail of $title', (tester) async {
        final app = await tester.runAsync(signedInState);
        final id = await tester.runAsync(() => idOf(app!.api, title));
        await pumpApp(tester, at: '/home/m/$id', size: size, textScale: _ax5, state: app);
        expect(tester.takeException(), isNull);
        await _scrollThrough(tester);
      });
    }

    testWidgets('AX5 on a $phone phone: search results (titles and people) stack instead of squeezing', (tester) async {
      await pumpApp(tester, at: '/discover/search', size: size, textScale: _ax5);
      for (final q in ['Severance', 'Nolan']) {
        await tester.enterText(find.byType(TextField), q);
        await settle(tester, 6);
        expect(tester.takeException(), isNull);
        await _scrollThrough(tester);
      }
    });

    testWidgets('AX5 on a $phone phone: a list', (tester) async {
      final app = await tester.runAsync(signedInState);
      final lists = await tester.runAsync(() => app!.api.lists());
      await pumpApp(tester, at: '/library/lists/${lists!.first.id}', size: size, textScale: _ax5, state: app);
      expect(tester.takeException(), isNull);
      await _scrollThrough(tester);
    });

    testWidgets('AX5 on a $phone phone: the add-to-list sheet', (tester) async {
      final app = await tester.runAsync(signedInState);
      final id = await tester.runAsync(() => idOf(app!.api, 'Dune'));
      await pumpApp(tester, at: '/home/m/$id', size: size, textScale: _ax5, state: app);
      await tester.tap(find.bySemanticsLabel('Diğer işlemler'));
      await settle(tester);
      await tester.ensureVisible(find.text('Bir listeme koy'));
      await tester.tap(find.text('Bir listeme koy'));
      await settle(tester);
      expect(find.text('Sessiz akşamlar'), findsOneWidget);
      expect(tester.takeException(), isNull);
    });

    testWidgets('AX5 on a $phone phone: headings scale fully; the bar keeps only its buttons', (tester) async {
      await pumpApp(tester, at: '/profile/settings', size: size, textScale: _ax5);
      // The heading follows the full text size unless a word would be wider than the line; then the widest word
      // just fills the line (no fixed cap, no word broken inside).
      final heading = tester.widget<RichText>(
        find.byWidgetPredicate((w) => w is RichText && w.text.toPlainText().startsWith('Hesabın sende')).first,
      );
      final line = size.width - 40;
      final style = heading.text.style!; // the heading's own size
      final widest = ['Hesabın', 'sende.']
          .map(
            (w) => (TextPainter(
              text: TextSpan(text: w, style: style),
              textDirection: TextDirection.ltr,
              textScaler: heading.textScaler,
            )..layout()).width,
          )
          .reduce((a, b) => a > b ? a : b);
      expect(widest, lessThanOrEqualTo(line + 0.5));
      final full = heading.textScaler.scale(10) >= 30.5;
      expect(full || widest > line * 0.95, isTrue, reason: 'scaled down only as far as the widest word needs');
      await tester.drag(_vertical.first, const Offset(0, -400));
      await settle(tester, 6);
      // The bar does not squeeze the title into one line at this size; the content keeps it.
      final barTitle = find.ancestor(of: find.text('Ayarlar'), matching: find.byType(AnimatedOpacity));
      expect(tester.widget<AnimatedOpacity>(barTitle.first).opacity, 0);
    });

    testWidgets('AX5 on a $phone phone: the swipe guide fits and scrolls', (tester) async {
      await pumpApp(tester, at: '/swipe', size: size, textScale: _ax5);
      expect(find.textContaining('Nasıl kullanılır'), findsOneWidget);
      expect(tester.takeException(), isNull);
    });
  }
}

/// Drags the main vertical scroll view down a few screens so lazily built rows are laid out too.
Future<void> _scrollThrough(WidgetTester tester) async {
  final vertical = _vertical;
  if (vertical.evaluate().isEmpty) return;
  for (var i = 0; i < 6; i++) {
    await tester.drag(vertical.first, const Offset(0, -500), warnIfMissed: false);
    await settle(tester, 6);
    expect(tester.takeException(), isNull);
  }
}

final _vertical = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
