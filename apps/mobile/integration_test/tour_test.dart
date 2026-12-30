import 'package:cinematch_mobile/app/app_state.dart';
import 'package:cinematch_mobile/core/widgets/pressable.dart';
import 'package:cinematch_mobile/data/models.dart';
import 'package:cinematch_mobile/data/sample/sample_api.dart';
import 'package:cinematch_mobile/main.dart';

import 'dart:io';
import 'dart:ui' as ui;

import 'package:flutter/material.dart';
import 'package:flutter/rendering.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:integration_test/integration_test.dart';

/// A walk through every flow on a real device or simulator, with screenshots for visual review:
///   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/tour_test.dart -d DEVICE_ID
/// Add --dart-define=TOUR_DIR=/absolute/folder to keep the screenshots.
/// It also checks the main flows end to end (navigation, swipe + undo, add to list, Tonight, library undo).
/// Where screenshots go: `--dart-define=TOUR_DIR=/abs/path` on a simulator (it shares the Mac's file system), else app temp.
final _tourDir = const String.fromEnvironment('TOUR_DIR').isNotEmpty
    ? const String.fromEnvironment('TOUR_DIR')
    : '${Directory.systemTemp.path}/tour';

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 1600]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  // iOS integration screenshots come back blank, so the tour renders the app's root boundary itself and writes PNGs.
  final root = GlobalKey();
  Future<void> capture(String name) async {
    final boundary = root.currentContext!.findRenderObject()! as RenderRepaintBoundary;
    final image = await boundary.toImage(pixelRatio: 2);
    final png = await image.toByteData(format: ui.ImageByteFormat.png);
    final dir = Directory(_tourDir)..createSync(recursive: true);
    File('${dir.path}/$name.png').writeAsBytesSync(png!.buffer.asUint8List());
  }

  Future<void> shot(WidgetTester t, String name, {int ms = 1800}) async {
    await wait(t, ms);
    await t.runAsync(() => capture(name));
  }

  void go(WidgetTester t, String location) => GoRouter.of(t.element(find.byType(Scaffold).last)).go(location);
  void push(WidgetTester t, String location) => GoRouter.of(t.element(find.byType(Scaffold).last)).push(location);

  Finder pressable(String label) => find.byWidgetPredicate((w) => w is Pressable && w.semanticLabel == label);
  Finder pressableStarting(String label) => find.byWidgetPredicate((w) => w is Pressable && (w.semanticLabel ?? '').startsWith(label));

  Future<void> scroll(WidgetTester t, double dy) async {
    await t.dragFrom(t.getCenter(find.byType(Scaffold).last), Offset(0, -dy));
    await wait(t, 900);
  }

  testWidgets('tour', (t) async {
    final app = AppState(SampleApi(latency: const Duration(milliseconds: 150)));
    final shots = Directory(_tourDir);
    if (shots.existsSync()) shots.deleteSync(recursive: true);
    await t.pumpWidget(
      RepaintBoundary(
        key: root,
        child: CineMatchApp(state: app),
      ),
    );

    // ---- signed out
    await shot(t, '01-welcome', ms: 3000);
    await t.tap(find.text('Giriş yap'));
    await wait(t);
    await t.tap(find.text('Giriş yap').last);
    await shot(t, '02-login-errors');
    await t.enterText(find.byType(TextField).at(0), 'deniz.kaya@ornek.com');
    await t.enterText(find.byType(TextField).at(1), 'ornek-sifre-1');
    await t.testTextInput.receiveAction(TextInputAction.done);
    await wait(t, 800);
    expect(app.signedIn, isTrue);

    // ---- home
    await shot(t, '03-home', ms: 3500);
    await scroll(t, 520);
    await shot(t, '04-home-rows');
    await scroll(t, 600);
    await shot(t, '05-home-bottom');

    // ---- swipe: first-visit guide, drag right, undo, swipe up
    await t.tap(find.bySemanticsLabel(RegExp('^Film kaydır, sekme')));
    await shot(t, '06a-swipe-guide', ms: 1500);
    await t.tap(find.text('İleri'));
    await wait(t, 600);
    await t.tap(find.text('İleri'));
    await shot(t, '06b-swipe-guide-up', ms: 1200);
    await t.tap(find.text('İleri'));
    await wait(t, 600);
    await t.tap(find.text('Başla'));
    await shot(t, '06-swipe', ms: 1500);
    final card = find.byWidgetPredicate((w) => w is Semantics && (w.properties.label ?? '').contains('Sağa kaydır'));
    // One continuous gesture: photographed mid-drag (the glass drop), then released past the threshold.
    final gesture = await t.startGesture(t.getTopLeft(card.first) + const Offset(60, 120));
    for (var i = 0; i < 9; i++) {
      await gesture.moveBy(const Offset(10, 0));
      await t.pump(const Duration(milliseconds: 16));
    }
    await t.runAsync(() => capture('07-swipe-dragging'));
    for (var i = 0; i < 8; i++) {
      await gesture.moveBy(const Offset(10, 0));
      await t.pump(const Duration(milliseconds: 16));
    }
    await gesture.up();
    await wait(t, 900);
    expect(pressableStarting('Son kararı geri al'), findsOneWidget);
    await t.tap(pressableStarting('Son kararı geri al'));
    await wait(t, 900);
    expect(pressableStarting('Son kararı geri al'), findsNothing);
    await t.drag(card.last, const Offset(0, -320));
    await shot(t, '08-swipe-after-up');
    await t.tap(find.bySemanticsLabel('Diğer işlemler'));
    await shot(t, '08b-swipe-actions', ms: 900);
    await t.tapAt(const Offset(20, 80));
    await wait(t, 800);

    // ---- detail from the swipe card
    await t.tap(card.last);
    await shot(t, '09-detail', ms: 3000);
    await t.tap(find.text('Listeme ekle'));
    await shot(t, '10-detail-added', ms: 900);
    await scroll(t, 600);
    await shot(t, '11-detail-overview');
    await scroll(t, 700);
    await shot(t, '12-detail-cast');
    await scroll(t, 700);
    await shot(t, '13-detail-audience');
    await t.tap(pressable('Diğer işlemler').last);
    await wait(t, 800);
    await t.tap(find.text('Bir listeme koy'));
    await shot(t, '14-add-to-list');
    await t.tap(pressableStarting('Sessiz akşamlar'));
    await wait(t, 800);
    await t.tapAt(const Offset(20, 80));
    await wait(t, 800);

    // ---- discover, filters, search, trends
    await t.tap(find.bySemanticsLabel(RegExp('^Keşfet, sekme')));
    await t.pump(const Duration(milliseconds: 110));
    await t.runAsync(() => capture('14b-tab-sliding'));
    await shot(t, '15-discover', ms: 2500);
    go(t, '/discover?browse=all');
    await shot(t, '15b-catalogue', ms: 2500);
    await t.tap(pressableStarting('Filtreler'));
    await shot(t, '16-filters');
    await t.tap(pressable('Gerilim'));
    await t.tap(find.text('Uygula'));
    await shot(t, '17-discover-filtered');
    push(t, '/discover/search');
    await wait(t, 900);
    await t.enterText(find.byType(TextField), 'nolan');
    await shot(t, '18-search');
    go(t, '/home/trends');
    await shot(t, '19-trends', ms: 2500);

    // ---- tonight
    push(t, '/tonight');
    await shot(t, '20-tonight-mood', ms: 2500);
    await t.tap(pressable('Düşünceli'));
    await wait(t, 900);
    await t.tap(pressable('Film'));
    await shot(t, '21-tonight-time', ms: 900);
    await t.tap(pressable('2 saate kadar'));
    await shot(t, '22-tonight-decision', ms: 3000);
    await t.tap(pressable('Kapat'));
    await wait(t, 900);

    // ---- library: undo line, lists, list detail
    go(t, '/library?view=watchlist');
    await shot(t, '23-library', ms: 2500);
    final more = find.byWidgetPredicate((w) => w is Pressable && (w.semanticLabel ?? '').endsWith(': diğer işlemler'));
    await t.ensureVisible(more.first);
    await wait(t, 400);
    await t.tap(more.first);
    await wait(t, 800);
    await t.tap(find.text('Listemden çıkar'));
    await shot(t, '24-library-undo', ms: 900);
    await t.tap(find.text('Geri al').first);
    await wait(t, 900);
    go(t, '/library?view=watchlist');
    await shot(t, '25-lists', ms: 2000);
    await t.tap(pressableStarting('Hafta sonu maratonu'));
    await shot(t, '26-list-detail', ms: 2500);

    // ---- profile, following, member, settings
    go(t, '/profile');
    await shot(t, '27-profile', ms: 2500);
    await scroll(t, 650);
    await shot(t, '28-film-dna');
    go(t, '/profile/following');
    await shot(t, '29-following', ms: 2000);
    go(t, '/profile/u/u-zeynep');
    await shot(t, '30-member', ms: 2000);
    await t.tap(find.text('Bildir'));
    await shot(t, '30b-report-member');
    await t.tap(find.text('Spam ya da reklam'));
    await wait(t);
    await t.tap(find.text('Engelle'));
    await wait(t);
    await t.tap(find.text('Engelle').last);
    await shot(t, '30c-blocked-member', ms: 2500);
    push(t, '/profile/settings/blocked');
    await shot(t, '30d-blocked-list', ms: 2000);
    await t.tap(find.text('Engeli kaldır').last);
    await wait(t);
    go(t, '/profile/settings');
    await shot(t, '31-settings', ms: 1500);

    // ---- offline state and light theme
    app.setOfflineSimulated(true);
    go(t, '/discover');
    await shot(t, '32-offline', ms: 1500);
    app.setOfflineSimulated(false);
    app.setThemeMode(ThemeMode.light);
    go(t, '/home');
    await shot(t, '33-light-home', ms: 2500);
    await scroll(t, 560);
    await shot(t, '34-light-home-rows');
    go(t, '/library?view=watchlist');
    await shot(t, '35-light-library', ms: 2000);
    app.setThemeMode(ThemeMode.dark);

    // ---- onboarding for a new account
    app.signOut();
    await wait(t, 900);
    go(t, '/register');
    await wait(t, 900);
    await t.enterText(find.byType(TextField).at(0), 'Ece');
    await t.enterText(find.byType(TextField).at(1), 'ece@ornek.com');
    await t.enterText(find.byType(TextField).at(2), 'sifre1234');
    await shot(t, '36-register', ms: 600);
    await t.testTextInput.receiveAction(TextInputAction.done);
    await shot(t, '37-onboarding', ms: 3000);
    expect(app.needsOnboarding, isTrue);
    final posters = find.byWidgetPredicate((w) => w is Pressable && w.toggled != null && (w.semanticLabel ?? '').contains(', '));
    for (var i = 0; i < 4; i++) {
      await t.tap(posters.at(i));
    }
    await shot(t, '38-onboarding-picked', ms: 800);
    await t.tap(find.text('Devam et'));
    await shot(t, '39-onboarding-rate');
    await t.tap(find.text('Tamamla'));
    await wait(t, 2500);
    expect(app.needsOnboarding, isFalse);
    expect((await app.api.libraryCounts()).watched, 4);
    expect(LibraryView.values, isNotEmpty);

    // ---- browsing without an account
    await app.signOut();
    await wait(t, 900);
    go(t, '/welcome');
    await wait(t, 900);
    await t.tap(find.text('Hesapsız göz at'));
    await shot(t, '40-guest-home', ms: 3000);
    expect(app.guest, isTrue);
    await scroll(t, 600);
    await shot(t, '41-guest-home-rows');
    go(t, '/swipe');
    await shot(t, '42-guest-swipe', ms: 1500);
    go(t, '/library');
    await shot(t, '43-guest-library', ms: 1500);
    go(t, '/profile');
    await shot(t, '44-guest-profile', ms: 1500);
    go(t, '/discover');
    await shot(t, '45-guest-discover', ms: 2500);
    final firstId = (await app.api.catalog(const CatalogQuery(), pageSize: 1)).items.first.media.id;
    go(t, '/home/m/$firstId');
    await shot(t, '46-guest-detail', ms: 3000);
    await t.tap(find.text('Listeme ekle'));
    await shot(t, '47-guest-sign-in-sheet', ms: 1200);
    expect(app.stateOf(firstId).inWatchlist, isFalse);
  });
}
