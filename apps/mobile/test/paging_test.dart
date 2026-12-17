import 'dart:async';

import 'package:cinematch_mobile/core/theme/theme.dart';
import 'package:cinematch_mobile/core/theme/tokens.dart';
import 'package:cinematch_mobile/core/widgets/paging.dart';
import 'package:cinematch_mobile/data/api.dart';
import 'package:cinematch_mobile/data/models.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

/// 50 numbered records, 10 per page; [overlap] makes every page repeat the previous page's last record (as a list that
/// gains an item between two requests would).
class FakePages {
  FakePages({this.overlap = false});
  final bool overlap;
  final requested = <int>[];
  final gates = <int, Completer<void>>{};
  final failing = <int>{};

  Future<PageOf<int>> fetch(int page) async {
    requested.add(page);
    if (gates[page] case final gate?) await gate.future;
    if (failing.remove(page)) throw const ApiException(ApiErrorKind.offline);
    final start = (page - 1) * 10 - (overlap && page > 1 ? 1 : 0);
    return PageOf([for (var i = start; i < page * 10; i++) i + 1], page: page, totalCount: 50, hasMore: page < 5);
  }
}

Future<void> pumpSection(WidgetTester tester, FakePages pages, {bool autoLoad = false, Object? reloadKey}) async {
  await tester.pumpWidget(
    MaterialApp(
      theme: buildTheme(CmColors.dark),
      home: Scaffold(
        body: CustomScrollView(
          slivers: [
            SliverToBoxAdapter(
              child: PagedSection<int>(
                reloadKey: reloadKey,
                autoLoad: autoLoad,
                fetch: pages.fetch,
                keyOf: (i) => i,
                header: (context, first) => Text('Toplam ${first.totalCount}'),
                itemBuilder: (context, i) => SizedBox(height: 200, child: Text('Kayıt $i')),
              ),
            ),
          ],
        ),
      ),
    ),
  );
  await tester.pump();
  await tester.pump();
}

Future<void> tapMore(WidgetTester tester) async {
  final more = find.text('Daha fazla göster');
  await tester.ensureVisible(more);
  await tester.pump();
  await tester.tap(more);
  await tester.pump(const Duration(milliseconds: 100));
}

void main() {
  testWidgets('loads one page, then the next on request; the total stays the server total', (tester) async {
    final pages = FakePages();
    await pumpSection(tester, pages);
    expect(pages.requested, [1]);
    expect(find.text('Toplam 50'), findsOneWidget);
    expect(find.text('Kayıt 10', skipOffstage: false), findsOneWidget);
    expect(find.text('Kayıt 11', skipOffstage: false), findsNothing);

    await tapMore(tester);
    await tester.pump();
    expect(pages.requested, [1, 2]);
    expect(find.text('Kayıt 20', skipOffstage: false), findsOneWidget);
    expect(find.text('Toplam 50'), findsOneWidget);
  });

  testWidgets('a record repeated across pages is shown once', (tester) async {
    final pages = FakePages(overlap: true);
    await pumpSection(tester, pages);
    await tapMore(tester);
    await tester.pump();
    expect(find.text('Kayıt 10', skipOffstage: false), findsOneWidget);
  });

  testWidgets('repeated taps while a page loads send one request', (tester) async {
    final pages = FakePages()..gates[2] = Completer<void>();
    await pumpSection(tester, pages);
    await tapMore(tester);
    // A second and third tap while the page is on its way.
    await tester.tap(find.text('Daha fazla göster'), warnIfMissed: false);
    await tester.tap(find.text('Daha fazla göster'), warnIfMissed: false);
    await tester.pump(const Duration(milliseconds: 100));
    expect(pages.requested, [1, 2]);
    pages.gates[2]!.complete();
    await tester.pump();
    await tester.pump();
    expect(pages.requested, [1, 2]);
    expect(find.text('Kayıt 20', skipOffstage: false), findsOneWidget);
  });

  testWidgets('a reload drops an answer still on its way', (tester) async {
    final pages = FakePages()..gates[2] = Completer<void>();
    await pumpSection(tester, pages, reloadKey: 'a');
    await tapMore(tester);
    await pumpSection(tester, pages, reloadKey: 'b'); // e.g. another filter
    pages.gates[2]!.complete();
    await tester.pump();
    await tester.pump();
    expect(find.text('Kayıt 11', skipOffstage: false), findsNothing);
    expect(pages.requested, [1, 2, 1]);
  });

  testWidgets('a failed page keeps what was loaded and offers a retry', (tester) async {
    final pages = FakePages()..failing.add(2);
    await pumpSection(tester, pages);
    await tapMore(tester);
    await tester.pump();
    expect(find.text('Kayıt 10', skipOffstage: false), findsOneWidget);
    expect(find.text('Tekrar dene'), findsOneWidget);
    await tester.ensureVisible(find.text('Tekrar dene'));
    await tester.pump();
    await tester.tap(find.text('Tekrar dene'));
    await tester.pump(const Duration(milliseconds: 100));
    await tester.pump();
    expect(find.text('Kayıt 20', skipOffstage: false), findsOneWidget);
  });

  testWidgets('near the end of the scroll view the next page loads by itself, not before', (tester) async {
    final pages = FakePages();
    await pumpSection(tester, pages, autoLoad: true);
    await tester.pump();
    expect(pages.requested, [1]); // 10 × 200 px is far taller than the screen: not near the end yet
    await tester.drag(find.byType(CustomScrollView), const Offset(0, -1500));
    await tester.pump();
    await tester.pump();
    expect(pages.requested, [1, 2]);
  });
}
