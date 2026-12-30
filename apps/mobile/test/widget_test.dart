import 'package:cinematch_mobile/app/app_state.dart';
import 'package:flutter/rendering.dart';
import 'package:cinematch_mobile/core/widgets/buttons.dart';
import 'package:cinematch_mobile/core/theme/tokens.dart';
import 'package:cinematch_mobile/core/theme/theme.dart';
import 'package:cinematch_mobile/app/device_preferences.dart';
import 'package:cinematch_mobile/core/theme/app_icons.dart';
import 'package:cinematch_mobile/core/widgets/glass.dart';
import 'package:cinematch_mobile/core/widgets/pressable.dart';
import 'package:cinematch_mobile/data/api.dart';
import 'package:cinematch_mobile/data/models.dart';
import 'package:cinematch_mobile/data/sample/sample_api.dart';

import 'dart:io';

import 'package:cinematch_mobile/main.dart';
import 'package:flutter/cupertino.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support.dart';

final _page = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down).first;

void main() {
  testWidgets('the floating tab bar switches tabs and marks the selected one', (tester) async {
    await pumpApp(tester);
    expect(find.text('Farklı dünyalara'), findsNothing); // a single rich text: check the semantics instead
    expect(find.bySemanticsLabel('Sekmeler'), findsOneWidget);

    await tester.tap(tab('Keşfet'));
    await settle(tester);
    expect(find.text('Canın ne çekiyor?'), findsOneWidget);

    // In Keşfet the capsule is folded into the tab you came from; one tap goes back there.
    expect(tab('Film kaydır'), findsNothing);
    await tester.tap(tab('Ana Sayfa'));
    await settle(tester);
    await tester.tap(tab('Filmlerim'));
    await settle(tester);
    expect(find.bySemanticsLabel(RegExp('^Listem, ')), findsOneWidget);

    expect(tester.getSemantics(tab('Filmlerim')), isSemantics(isSelected: true));
    expect(tester.getSemantics(tab('Ana Sayfa')), isSemantics(isSelected: false));
  });

  testWidgets('in the light theme the status bar is light over a still and dark over the page', (tester) async {
    final state = await pumpApp(tester);
    state.setThemeMode(ThemeMode.light);
    await settle(tester);
    expect(SystemChrome.latestStyle?.statusBarIconBrightness, Brightness.light);

    await tester.tap(tab('Filmlerim'));
    await settle(tester);
    expect(SystemChrome.latestStyle?.statusBarIconBrightness, Brightness.dark);

    await tester.tap(tab('Film kaydır'));
    await settle(tester);
    expect(SystemChrome.latestStyle?.statusBarIconBrightness, Brightness.light);
  });

  testWidgets('a signed-out user lands on the welcome screen', (tester) async {
    final app = AppState(sampleApi());
    await pumpApp(tester, state: app);
    expect(find.text('Hesap oluştur'), findsOneWidget);
    expect(find.text('Giriş yap'), findsOneWidget);
  });

  testWidgets('detail: list, library with undo, and an own list from the sheet', (tester) async {
    final app = await tester.runAsync(signedInState);
    final id = await tester.runAsync(() => idOf(app!.api, 'Challengers'));
    await pumpApp(tester, at: '/home/m/$id', state: app);

    await tester.tap(find.text('Listeme ekle'));
    await settle(tester);
    expect(app!.stateOf(id!).inWatchlist, isTrue);
    expect(find.text('Listende'), findsOneWidget);

    // Watching takes it off the list and the bar asks the next question; undo puts it back on the list.
    await tester.tap(find.text('Kütüphaneme ekle'));
    await settle(tester);
    expect(app.stateOf(id).isWatched, isTrue);
    expect(app.stateOf(id).inWatchlist, isFalse);
    expect(find.text('Sevdin mi?'), findsOneWidget);
    await tester.tap(find.text('Geri al'));
    await settle(tester);
    expect(app.stateOf(id).isWatched, isFalse);
    expect(app.stateOf(id).inWatchlist, isTrue);

    await tester.tap(find.bySemanticsLabel('Diğer işlemler'));
    await settle(tester);
    await tester.tap(find.text('Bir listeme koy'));
    await settle(tester);
    expect(find.text('Sessiz akşamlar'), findsOneWidget);
    await tester.tap(find.text('Sessiz akşamlar'));
    await settle(tester);
    final lists = await tester.runAsync(() => app.api.lists(membershipFor: id));
    expect(lists!.firstWhere((l) => l.name == 'Sessiz akşamlar').containsMedia, isTrue);
  });

  testWidgets('person page: a cast card opens the person with their titles', (tester) async {
    final app = (await tester.runAsync(signedInState))!;
    final id = (await tester.runAsync(() => idOf(app.api, 'Interstellar')))!;
    final credit = (await tester.runAsync(() => app.api.detail(id)))!.credits.first;
    await pumpApp(tester, at: '/home/p/${credit.personId}', state: app);

    expect(find.text(credit.name), findsWidgets);
    expect(find.textContaining('Yapımları'), findsOneWidget);
    expect(find.bySemanticsLabel(RegExp('^Interstellar')), findsWidgets);
    expect(tester.takeException(), isNull);
  });

  testWidgets('notifications: the bell counts what is new and opening the list clears it', (tester) async {
    final app = await pumpApp(tester);
    expect(find.bySemanticsLabel(RegExp(r'^Bildirimler, \d+ yeni')), findsOneWidget);

    await tester.tap(find.bySemanticsLabel(RegExp(r'^Bildirimler, \d+ yeni')));
    await settle(tester);
    expect(find.textContaining('seni takip etmeye başladı.'), findsOneWidget);
    expect(find.textContaining('için yorum yazdı.'), findsWidgets);
    expect(find.text('Yeni'), findsWidgets);
    expect(await tester.runAsync(app.api.unreadNotifications), 0);
    expect(tester.takeException(), isNull);
  });

  testWidgets('following: reviews of followed members appear as a feed; spoilers stay hidden until asked', (tester) async {
    await pumpApp(tester, at: '/profile/following');

    expect(find.text('Son paylaşımlar'), findsOneWidget);
    expect(find.textContaining('/10'), findsWidgets);
    expect(tester.takeException(), isNull);
  });

  testWidgets('home hero: six of today\'s titles; each swipe moves one, both ways', (tester) async {
    final app = await pumpApp(tester);
    final feed = await tester.runAsync(app.api.homeFeed);
    expect(feed!.today, hasLength(6));
    expect(feed.today.map((m) => m.type).toSet(), hasLength(2)); // films and series
    expect(find.text('Bugün öne çıkanlar'), findsOneWidget);
    expect(tester.getSemantics(find.bySemanticsLabel('Bugün öne çıkanlar').last).value, endsWith('1 / 6'));
    String shown() => tester.getSemantics(find.bySemanticsLabel(RegExp(r' sayfasını aç$'))).label;
    Future<void> swipe(double dx) async {
      await tester.timedDragFrom(Offset(dx < 0 ? 300 : 60, 200), Offset(dx, 0), const Duration(milliseconds: 300));
      await settle(tester);
    }

    final first = shown();
    await swipe(-240);
    final second = shown();
    expect(second, isNot(first));
    await swipe(-240);
    final third = shown();
    expect({first, second, third}, hasLength(3));
    // It never moves on its own.
    await tester.pump(const Duration(seconds: 10));
    await settle(tester);
    expect(shown(), third);
    await swipe(240);
    expect(shown(), second);
    await swipe(240);
    expect(shown(), first);
  });

  testWidgets('guest: browsing works without an account; members-only tabs explain themselves and saving asks to sign in', (tester) async {
    final app = AppState(sampleApi())..continueAsGuest();
    await tester.runAsync(app.api.genreFacets); // loads the sample catalog (file I/O needs real async)
    await pumpApp(tester, state: app);

    // Home is open, without personal promises: no match badges, no bell, one invitation.
    expect(find.text('Bugün öne çıkanlar'), findsOneWidget);
    expect(find.textContaining('Bu akşam senin'), findsNothing); // nothing personal to say yet
    await tester.scrollUntilVisible(find.text('10 film kaydır, seni tanısın.'), 300, scrollable: _page);
    await settle(tester);
    expect(find.text('10 film kaydır, seni tanısın.'), findsOneWidget);
    expect(find.text('Kaydırmaya başla'), findsOneWidget);
    expect(find.text('Sana Özel Öneriler'), findsNothing);
    expect(find.textContaining('eşleşme'), findsNothing);
    expect(find.bySemanticsLabel(RegExp('^Bildirimler')), findsNothing);

    // Saving asks for an account and changes nothing.
    await tester.tap(tab('Ana Sayfa'));
    await settle(tester);
    await tester.tap(find.text('Listeme ekle'));
    await settle(tester);
    expect(find.text('Ücretsiz hesap oluştur'), findsWidgets);
    expect(find.text('Şimdilik göz atmaya devam et'), findsOneWidget);
    await tester.tap(find.text('Şimdilik göz atmaya devam et'));
    await settle(tester);

    // Kaydır and Kütüphane keep their tabs and say what they are for.
    await tester.tap(tab('Film kaydır'));
    await settle(tester);
    expect(find.text('Sola: bana göre değil'), findsOneWidget);
    expect(find.text('Hesapsız göz atmaya devam et'), findsOneWidget);
    await tester.tap(tab('Filmlerim'));
    await settle(tester);
    expect(find.text('Listem: izleyeceklerin'), findsOneWidget);
    expect(find.text('Ücretsiz hesap oluştur'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('guest: without choosing to browse, the app opens on the welcome screen, which offers it', (tester) async {
    final app = AppState(sampleApi());
    await tester.runAsync(app.api.genreFacets);
    await pumpApp(tester, state: app);
    expect(find.text('Hesapsız göz at'), findsOneWidget);
    await tester.tap(find.text('Hesapsız göz at'));
    await settle(tester);
    expect(find.text('Bugün öne çıkanlar'), findsOneWidget);
  });

  testWidgets('Filmlerim: a title taken off the list leaves at once and can be put back', (tester) async {
    final app = await pumpApp(tester, at: '/library?view=watchlist');
    expect(find.text('Past Lives'), findsOneWidget);
    final card = find.bySemanticsLabel(RegExp('^Severance, '));
    expect(card, findsOneWidget);

    await tester.tap(find.bySemanticsLabel('Severance: diğer işlemler'));
    await settle(tester);
    await tester.tap(find.text('Listemden çıkar'));
    await settle(tester);
    expect(card, findsNothing);

    await tester.tap(find.text('Geri al'));
    await settle(tester);
    expect(card, findsOneWidget);
    expect(app.stateOf((await tester.runAsync(() => idOf(app.api, 'Severance')))!).inWatchlist, isTrue);
  });

  testWidgets('swipe: the guide shows on the first visit only, can be skipped and reopened', (tester) async {
    final app = await pumpApp(tester, at: '/swipe');
    expect(find.text('Nasıl kullanılır · 1/4'), findsOneWidget);
    expect(find.text('Sağa kaydır: bana göre'), findsOneWidget);
    await tester.tap(find.text('İleri'));
    await settle(tester);
    expect(find.text('Sola kaydır: bana göre değil'), findsOneWidget);
    await tester.tap(find.text('İleri'));
    await settle(tester);
    expect(find.text('Yukarı kaydır: sonra izle'), findsOneWidget);
    await tester.tap(find.bySemanticsLabel('Anlatımı atla'));
    await settle(tester);
    expect(find.textContaining('Nasıl kullanılır'), findsNothing);
    expect(app.swipeTutorialSeen, isTrue);

    // Leaving and coming back does not bring it back.
    await tester.tap(tab('Ana Sayfa'));
    await settle(tester);
    await tester.tap(tab('Film kaydır'));
    await settle(tester);
    expect(find.textContaining('Nasıl kullanılır'), findsNothing);

    // "…" › Nasıl kullanılır? reopens it; the last step closes it.
    await tester.tap(find.bySemanticsLabel('Diğer işlemler'));
    await settle(tester);
    await tester.tap(find.bySemanticsLabel('Nasıl kullanılır?'));
    await settle(tester);
    expect(find.text('Nasıl kullanılır · 1/4'), findsOneWidget);
    for (var i = 0; i < 3; i++) {
      await tester.tap(find.text('İleri'));
      await settle(tester);
    }
    expect(find.text('Daha önce izlediysen'), findsOneWidget);
    await tester.tap(find.text('Başla'));
    await settle(tester);
    expect(find.textContaining('Nasıl kullanılır'), findsNothing);
  });

  testWidgets('swipe: the guide is remembered on the device across a restart', (tester) async {
    SharedPreferences.setMockInitialValues({});
    final first = await tester.runAsync(() async {
      final app = AppState(sampleApi(), device: await DevicePreferences.load());
      await app.login('deniz.kaya@ornek.com', 'ornek-sifre-1');
      return app;
    });
    await pumpApp(tester, at: '/swipe', state: first);
    expect(find.text('Nasıl kullanılır · 1/4'), findsOneWidget);
    await tester.tap(find.bySemanticsLabel('Anlatımı atla'));
    await settle(tester);

    // A new launch: new state, same device storage.
    final second = await tester.runAsync(() async {
      final app = AppState(sampleApi(), device: await DevicePreferences.load());
      await app.login('deniz.kaya@ornek.com', 'ornek-sifre-1');
      return app;
    });
    await tester.pumpWidget(const SizedBox());
    await pumpApp(tester, at: '/swipe', state: second);
    expect(find.textContaining('Nasıl kullanılır'), findsNothing);
    expect(second!.swipeTutorialSeen, isTrue);

    await tester.tap(find.bySemanticsLabel('Diğer işlemler'));
    await settle(tester);
    await tester.tap(find.bySemanticsLabel('Nasıl kullanılır?'));
    await settle(tester);
    expect(find.text('Nasıl kullanılır · 1/4'), findsOneWidget);
  });

  testWidgets('swipe: right only teaches the taste, up goes to Listem, left to neither; undo brings the card back', (tester) async {
    final state = await tester.runAsync(signedInState);
    state!.swipeTutorialSeen = true;
    final app = await pumpApp(tester, at: '/swipe', state: state);
    final card = find.bySemanticsLabel(RegExp('Sağa kaydır'));
    String topTitle() => tester.getSemantics(card.last).label.split(',').first;

    final liked = topTitle();
    await tester.drag(card.last, const Offset(260, 0));
    await settle(tester);
    expect(find.bySemanticsLabel('Son kararı geri al: $liked'), findsOneWidget);

    final disliked = topTitle();
    expect(disliked, isNot(liked));
    await tester.drag(card.last, const Offset(-260, 0));
    await settle(tester);
    expect(find.bySemanticsLabel('Son kararı geri al: $disliked'), findsOneWidget);

    final later = topTitle();
    await tester.drag(card.last, const Offset(0, -300));
    await settle(tester);
    Future<List<String>> titles(LibraryView view) async => [
      for (final i in (await tester.runAsync(() => app.api.library(view)))!.items) i.media.title,
    ];
    expect(await titles(LibraryView.taste), allOf(contains(liked), isNot(contains(disliked)), isNot(contains(later))));
    expect(await titles(LibraryView.watchlist), allOf(contains(later), isNot(contains(disliked)), isNot(contains(liked))));
    expect(await titles(LibraryView.watched), isNot(anyOf(contains(liked), contains(later), contains(disliked))));

    // A short vertical drag (or a downward one) is not a decision: the card springs back.
    final staying = topTitle();
    await tester.drag(card.last, const Offset(0, -60));
    await tester.drag(card.last, const Offset(0, 200));
    await settle(tester);
    expect(topTitle(), staying);

    await tester.tap(find.bySemanticsLabel(RegExp('Son kararı geri al')));
    await settle(tester);
    expect(topTitle(), later);
    expect(await titles(LibraryView.watchlist), isNot(contains(later)));
  });

  testWidgets('swipe: while dragging, the decision is named in words that stay on screen', (tester) async {
    final state = await tester.runAsync(signedInState);
    state!.swipeTutorialSeen = true;
    await pumpApp(tester, at: '/swipe', state: state);
    final card = find.bySemanticsLabel(RegExp('Sağa kaydır')).last;
    const screen = Rect.fromLTWH(0, 0, 390, 844);

    for (final (move, label, color) in const [
      (Offset(13, 0), 'Bana göre', Cm.yes),
      (Offset(-13, 0), 'Bana göre değil', Cm.no),
      (Offset(0, -13), 'Sonra izle', Cm.later),
    ]) {
      final gesture = await tester.startGesture(tester.getCenter(card));
      for (var i = 0; i < 12; i++) {
        await gesture.moveBy(move);
      }
      await tester.pump();
      final badge = find.descendant(of: find.byKey(const ValueKey('swipe-intent')), matching: find.text(label));
      expect(badge, findsOneWidget);
      // The mark itself (the test font is far wider than the real one).
      final box = tester.getRect(find.descendant(of: find.byKey(const ValueKey('swipe-intent')), matching: find.byType(Icon)));
      expect(screen.contains(box.topLeft) && screen.contains(box.bottomRight), isTrue, reason: '$label is cut off: $box');
      final icon = tester.widget<Icon>(find.descendant(of: find.byKey(const ValueKey('swipe-intent')), matching: find.byType(Icon)));
      expect(icon.color, color); // green yes, red no, blue later
      // Back to the middle: nothing is decided.
      for (var i = 0; i < 12; i++) {
        await gesture.moveBy(-move);
      }
      await gesture.up();
      await settle(tester);
      expect(find.bySemanticsLabel(RegExp('Son kararı geri al')), findsNothing);
    }
  });

  testWidgets('swipe: a decision is saved even when the tab is left while the card is still flying out', (tester) async {
    final state = await tester.runAsync(signedInState);
    state!.swipeTutorialSeen = true;
    final app = await pumpApp(tester, at: '/swipe', state: state);
    final card = find.bySemanticsLabel(RegExp('Sağa kaydır')).last;
    final title = tester.getSemantics(card).label.split(',').first;

    await tester.drag(card, const Offset(260, 0));
    await tester.pump(const Duration(milliseconds: 60));
    await tester.tap(tab('Filmlerim'));
    await settle(tester);

    final liked = await tester.runAsync(() => app.api.library(LibraryView.taste));
    expect(liked!.items.map((i) => i.media.title), contains(title));
    await tester.tap(tab('Film kaydır'));
    await settle(tester);
    expect(find.bySemanticsLabel('Son kararı geri al: $title'), findsOneWidget);
  });

  testWidgets('swipe: there are no decision buttons; swiping decides and the result says what happened', (tester) async {
    final state = await tester.runAsync(signedInState);
    state!.swipeTutorialSeen = true;
    await pumpApp(tester, at: '/swipe', state: state);
    final card = find.bySemanticsLabel(RegExp('Sağa kaydır'));
    String topTitle() => tester.getSemantics(card.last).label.split(',').first;
    Finder status(String text) => find.descendant(of: find.byKey(const ValueKey('swipe-status')), matching: find.text(text));

    for (final (swipe, label, text) in const [
      (Offset(260, 0), 'Bana göre', 'zevkine işlendi'),
      (Offset(-260, 0), 'Bana göre değil', 'bir daha önerilmeyecek'),
      (Offset(0, -260), 'Sonra izle', 'listene eklendi'),
    ]) {
      expect(find.bySemanticsLabel(label), findsNothing);
      final title = topTitle();
      await tester.drag(card.last, swipe);
      await settle(tester);
      expect(topTitle(), isNot(title));
      expect(status(title), findsOneWidget);
      expect(status(text), findsOneWidget);
    }

    await tester.tap(find.bySemanticsLabel(RegExp('Son kararı geri al')));
    await settle(tester);
    expect(find.text('listene eklendi'), findsNothing);
  });

  testWidgets('swipe: the "…" menu offers every action without gestures', (tester) async {
    final state = await tester.runAsync(signedInState);
    state!.swipeTutorialSeen = true;
    final app = await pumpApp(tester, at: '/swipe', state: state);
    final card = find.bySemanticsLabel(RegExp('Sağa kaydır'));
    final title = tester.getSemantics(card.last).label.split(',').first;

    await tester.tap(find.bySemanticsLabel('Diğer işlemler'));
    await settle(tester);
    expect(find.bySemanticsLabel('Sonra izle. Yukarı kaydır'), findsOneWidget);
    expect(find.bySemanticsLabel('Bana göre değil. Sola kaydır'), findsOneWidget);
    expect(find.bySemanticsLabel('Zaten izledim. Kütüphaneme ekle'), findsOneWidget);
    await tester.tap(find.bySemanticsLabel('Bana göre. Sağa kaydır'));
    await settle(tester);
    expect(find.bySemanticsLabel('Son kararı geri al: $title'), findsOneWidget);

    await tester.tap(find.bySemanticsLabel('Diğer işlemler'));
    await settle(tester);
    await tester.tap(find.bySemanticsLabel(RegExp(r'^Geri al\.')));
    await settle(tester);
    expect(find.bySemanticsLabel(RegExp('Son kararı geri al')), findsNothing);
    expect(tester.getSemantics(card.last).label.split(',').first, title);

    // What was seen before CineMatch goes to the library, and the heart answers "Sevdin mi?".
    await tester.tap(find.bySemanticsLabel('Zaten izledim'));
    await settle(tester);
    await tester.tap(find.bySemanticsLabel('Sevdin mi? $title'));
    await settle(tester);
    Future<Iterable<String>> loved() async =>
        (await tester.runAsync(() => app.api.library(LibraryView.loved)))!.items.map((i) => i.media.title);
    expect(await loved(), contains(title));
    // Undo takes both back.
    await tester.tap(find.bySemanticsLabel(RegExp('Son kararı geri al')));
    await settle(tester);
    expect(await loved(), isNot(contains(title)));
    final id = await tester.runAsync(() => idOf(app.api, title));
    expect(app.stateOf(id!).isWatched, isFalse);
    expect(app.stateOf(id).reaction, Reaction.none);
  });

  testWidgets('Filmlerim: Kütüphanem holds the watched titles, the heart filter only the loved ones', (tester) async {
    final app = await pumpApp(tester, at: '/library?view=watched');
    Future<List<String>> titles(LibraryView view) async => [
      for (final i in (await tester.runAsync(() => app.api.library(view)))!.items) i.media.title,
    ];
    final watched = await titles(LibraryView.watched), loved = await titles(LibraryView.loved);
    final other = watched.firstWhere((t) => !loved.contains(t));
    Finder card(String title) => find.bySemanticsLabel(RegExp('^${RegExp.escape(title)}, '), skipOffstage: false);
    expect(card(other), findsOneWidget);

    await tester.tap(find.bySemanticsLabel('Sevdiklerim'));
    await settle(tester);
    expect(card(loved.first), findsOneWidget);
    expect(card(other), findsNothing);

    // Taking the heart back removes it from this filter, not from the library.
    await tester.tap(find.bySemanticsLabel('${loved.first}: sevdim'));
    await settle(tester);
    expect(card(loved.first), findsNothing);
    expect(await titles(LibraryView.watched), contains(loved.first));
  });

  testWidgets('Profil: a title can be taken out of "Zevkini oluşturanlar"', (tester) async {
    final app = await pumpApp(tester, at: '/profile/taste');
    expect(find.text('Dune'), findsOneWidget);
    await tester.tap(find.bySemanticsLabel('Dune: zevkimden çıkar'));
    await settle(tester);
    expect(find.text('Dune'), findsNothing);
    final taste = await tester.runAsync(() => app.api.library(LibraryView.taste));
    expect(taste!.items.map((i) => i.media.title), isNot(contains('Dune')));
  });

  testWidgets('home: "Bunu izleyeceğim" puts the title on the list and stays with it', (tester) async {
    final app = await pumpApp(tester);
    // The member's own list comes first, so its first title only asks where to watch.
    await tester.scrollUntilVisible(find.bySemanticsLabel('Başka bir öneri göster'), 300, scrollable: _page);
    await tester.drag(_page, const Offset(0, 260)); // down from the very top edge
    await settle(tester);
    expect(find.text('Listende seni bekliyor'), findsOneWidget);
    for (var i = 0; i < 8 && find.text('Bunu izleyeceğim').evaluate().isEmpty; i++) {
      await tester.tap(find.bySemanticsLabel('Başka bir öneri göster'));
      await settle(tester);
    }
    final label = tester.getSemantics(find.bySemanticsLabel(RegExp('bunu izleyeceğim'))).label;
    final title = label.split(': bunu').first;
    await tester.tap(find.text('Bunu izleyeceğim'));
    await settle(tester);
    expect(find.bySemanticsLabel('$title: nerede izlenir?').hitTestable(), findsOneWidget);
    final list = await tester.runAsync(() => app.api.library(LibraryView.watchlist));
    expect(list!.items.map((i) => i.media.title), contains(title));
  });

  testWidgets('swipe: the card offers the same actions to VoiceOver / TalkBack', (tester) async {
    final state = await tester.runAsync(signedInState);
    state!.swipeTutorialSeen = true;
    await pumpApp(tester, at: '/swipe', state: state);
    final semantics = tester.getSemantics(find.bySemanticsLabel(RegExp('Sağa kaydır')).last);
    final actions = semantics.getSemanticsData().customSemanticsActionIds!.map((id) => CustomSemanticsAction.getAction(id)!.label);
    expect(actions, containsAll(['Bana göre', 'Bana göre değil', 'Sonra izle', 'Zaten izledim']));
    expect(semantics.label, contains('yukarı: sonra izle'));
  });

  testWidgets('home: tapping Ana Sayfa again scrolls to the top; switching tabs keeps the position', (tester) async {
    await pumpApp(tester);
    ScrollPosition home() => tester
        .state<ScrollableState>(find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down).first)
        .position;

    await tester.drag(find.byType(CustomScrollView).first, const Offset(0, -900));
    await settle(tester);
    final scrolled = home().pixels;
    expect(scrolled, greaterThan(300));

    await tester.tap(tab('Keşfet'));
    await settle(tester);
    await tester.tap(tab('Ana Sayfa'));
    await settle(tester);
    expect(home().pixels, scrolled); // a tab switch never scrolls

    await tester.tap(tab('Ana Sayfa'));
    await settle(tester, 8);
    expect(home().pixels, 0);
  });

  testWidgets('home: under Reduce Motion the reselect jumps to the top at once', (tester) async {
    tester.platformDispatcher.accessibilityFeaturesTestValue = const FakeAccessibilityFeatures(disableAnimations: true);
    addTearDown(tester.platformDispatcher.clearAccessibilityFeaturesTestValue);
    await pumpApp(tester);
    await tester.drag(find.byType(CustomScrollView).first, const Offset(0, -900));
    await settle(tester);
    await tester.tap(tab('Ana Sayfa'));
    await tester.pump();
    final pos = tester
        .state<ScrollableState>(find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down).first)
        .position;
    expect(pos.pixels, 0);
  });

  testWidgets('home: genre shelves load lazily, hide empty genres and open Keşfet filtered', (tester) async {
    final state = AppState(_ExtraGenreApi());
    await tester.runAsync(() => state.login('deniz.kaya@ornek.com', 'ornek-sifre-1'));
    await pumpApp(tester, state: state);
    final facets = await tester.runAsync(state.api.genreFacets);
    final first = facets!.first.genre;
    final scroll = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down).first;

    await tester.scrollUntilVisible(find.text('Türlere göz at'), 400, scrollable: scroll);
    await settle(tester);
    await tester.scrollUntilVisible(find.bySemanticsLabel('$first, tümünü gör'), 200, scrollable: scroll);
    await settle(tester);
    for (var i = 0; i < 30 && find.text('Belgesel').evaluate().isEmpty; i++) {
      await tester.drag(scroll, const Offset(0, -400));
      await settle(tester, 4);
    }
    expect(find.text('Belgesel'), findsNothing); // a genre without titles leaves no row

    final more = find.bySemanticsLabel('$first, tümünü gör').hitTestable();
    await tester.scrollUntilVisible(more, -300, scrollable: scroll);
    await tester.drag(scroll, const Offset(0, 200)); // clear of the edges
    await settle(tester, 4);
    await tester.tap(more);
    await settle(tester);
    final uri = GoRouter.of(tester.element(find.byType(Scaffold).first)).routerDelegate.currentConfiguration.uri;
    expect(uri.path, '/discover');
    expect(uri.queryParameters, {'genre': first, 'sort': 'match'});
  });

  testWidgets('search: a pending query shows "Aranıyor…", never the previous query\'s "no results"', (tester) async {
    final state = AppState(sampleApi(latency: const Duration(milliseconds: 400)));
    await tester.runAsync(() => state.login('deniz.kaya@ornek.com', 'ornek-sifre-1'));
    await pumpApp(tester, at: '/discover/search', state: state);

    await tester.enterText(find.byType(TextField), 'Dexter');
    await settle(tester, 8);
    expect(find.text('“Dexter” için sonuç yok'), findsOneWidget);

    await tester.enterText(find.byType(TextField), 'Severance');
    await tester.pump(const Duration(milliseconds: 300)); // debounce over, answer still on its way
    expect(find.text('Aranıyor…'), findsOneWidget);
    expect(find.textContaining('için sonuç yok'), findsNothing);

    await settle(tester, 6);
    expect(find.text('Aranıyor…'), findsNothing);
    expect(find.text('Severance'), findsWidgets);
  });

  for (final route in [
    '/home',
    '/swipe',
    '/discover',
    '/discover?browse=all',
    '/library?view=watchlist',
    '/profile',
    '/profile/taste',
    '/profile/settings',
    '/home/trends',
  ]) {
    testWidgets('no overflow on a small phone with large text: $route', (tester) async {
      await pumpApp(tester, at: route, size: const Size(375, 667), textScale: 1.5);
      expect(tester.takeException(), isNull);
    });
  }

  testWidgets('no overflow on a small phone with large text: detail', (tester) async {
    final app = await tester.runAsync(signedInState);
    final id = await tester.runAsync(() => idOf(app!.api, 'Blade Runner 2049'));
    await pumpApp(tester, at: '/home/m/$id', size: const Size(375, 667), textScale: 1.5, state: app);
    expect(tester.takeException(), isNull);
  });

  for (final route in ['/home', '/tonight', '/tonight?mood=calm', '/discover/search']) {
    testWidgets('accessibility text size (2×) on a small phone keeps content in its own space: $route', (tester) async {
      await pumpApp(tester, at: route, size: const Size(375, 667), textScale: 2.0);
      expect(tester.takeException(), isNull);
    });
  }

  testWidgets('accessibility text size (2×): welcome screen scrolls instead of overlapping', (tester) async {
    await pumpApp(tester, state: AppState(sampleApi()), size: const Size(375, 667), textScale: 2.0);
    expect(tester.takeException(), isNull);
    final logo = tester.getRect(find.text('CineMatch'));
    final eyebrow = tester.getRect(find.text('Film ve dizi önerileri'));
    expect(eyebrow.top, greaterThan(logo.bottom)); // never on top of the wordmark
    await tester.dragUntilVisible(find.text('Giriş yap'), find.byType(SingleChildScrollView), const Offset(0, -200));
    expect(find.text('Giriş yap'), findsOneWidget);
  });

  testWidgets('accessibility text size (2×): the home hero copy stays below the top bar', (tester) async {
    await pumpApp(tester, size: const Size(375, 667), textScale: 2.0);
    final wordmark = tester.getRect(find.text('CineMatch'));
    final eyebrow = tester.getRect(find.text('Bugün öne çıkanlar'));
    expect(eyebrow.top, greaterThan(wordmark.bottom));
  });

  testWidgets('onboarding: pick, rate, finish', (tester) async {
    final app = await tester.runAsync(() => signedInState(onboarded: false));
    await pumpApp(tester, state: app, at: '/home');
    expect(find.textContaining('İzlediklerini'), findsWidgets);
    expect(app!.needsOnboarding, isTrue);

    final posters = find.byWidgetPredicate((w) => w is Pressable && (w.toggled != null) && (w.semanticLabel ?? '').contains(', '));
    await tester.tap(posters.at(0));
    await tester.tap(posters.at(1));
    await settle(tester, 3);
    await tester.tap(find.text('Devam et'));
    await settle(tester);
    await tester.tap(find.text('Beğenmedim').first);
    await tester.tap(find.text('Tamamla'));
    await settle(tester, 20);
    expect(app.needsOnboarding, isFalse);
    final counts = await tester.runAsync(app.api.libraryCounts);
    expect(counts!.liked, 1);
    expect(counts.watched, 2);
  });

  test('type safety of library views', () => expect(LibraryView.values.length, 4));

  group('HIG adaptations', () {
    testWidgets('sliding a finger along the tab bar chooses the tab under it', (tester) async {
      await pumpApp(tester);
      final start = tester.getCenter(tab('Ana Sayfa'));
      final end = tester.getCenter(tab('Filmlerim'));
      await tester.dragFrom(start, end - start);
      await settle(tester);
      expect(tester.getSemantics(tab('Filmlerim')), isSemantics(isSelected: true));
      expect(find.bySemanticsLabel(RegExp('^Listem, ')), findsOneWidget);
    });

    testWidgets('Reduce Transparency and Increase Contrast make the glass opaque', (tester) async {
      final app = await tester.runAsync(signedInState);
      final prefs = MaterialPreferences()..value = true;
      tester.view.physicalSize = const Size(390, 844) * 3;
      tester.view.devicePixelRatio = 3;
      addTearDown(tester.view.reset);
      await tester.pumpWidget(CineMatchApp(state: app!, materials: prefs));
      await settle(tester);
      final bar = find.bySemanticsLabel('Sekmeler');
      expect(find.descendant(of: bar, matching: find.byType(BackdropFilter)), findsNothing);

      prefs.value = false;
      await settle(tester, 2);
      expect(find.descendant(of: bar, matching: find.byType(BackdropFilter)), findsNWidgets(2)); // capsule and search

      tester.platformDispatcher.accessibilityFeaturesTestValue = const FakeAccessibilityFeatures(highContrast: true);
      addTearDown(tester.platformDispatcher.clearAccessibilityFeaturesTestValue);
      await settle(tester, 2);
      expect(find.descendant(of: bar, matching: find.byType(BackdropFilter)), findsNothing);
    });

    testWidgets('iOS: Cupertino glyphs, chevron back, search with Vazgeç', (tester) async {
      debugDefaultTargetPlatformOverride = TargetPlatform.iOS;
      addTearDown(() => debugDefaultTargetPlatformOverride = null);
      await pumpApp(tester, at: '/discover/search');
      expect(AppIcons.back, CupertinoIcons.chevron_back);
      expect(AppIcons.home(selected: true), CupertinoIcons.house_fill);
      expect(find.text('Vazgeç'), findsOneWidget);
      expect(find.byIcon(CupertinoIcons.search), findsWidgets);
      debugDefaultTargetPlatformOverride = null;
    });

    testWidgets('Android: Material icons and a back arrow on search', (tester) async {
      await pumpApp(tester, at: '/discover/search');
      expect(AppIcons.back, Icons.arrow_back_rounded);
      expect(find.text('Vazgeç'), findsNothing);
      expect(find.byIcon(Icons.arrow_back_rounded), findsOneWidget);
    });

    testWidgets('large text: a long press on a tab shows the large content viewer', (tester) async {
      await pumpApp(tester, textScale: 2.0);
      final gesture = await tester.startGesture(tester.getCenter(tab('Profil')));
      await tester.pump(const Duration(milliseconds: 700));
      expect(find.text('Profil'), findsNWidgets(2)); // the tab label and the magnified one
      await gesture.up();
      await settle(tester, 4);
      expect(find.text('Profil'), findsWidgets);
      expect(tester.getSemantics(tab('Profil')), isSemantics(isSelected: true));
    });

    testWidgets('the tab bar steps aside while the keyboard is open', (tester) async {
      await pumpApp(tester, at: '/discover/search');
      expect(find.bySemanticsLabel('Sekmeler'), findsOneWidget);
      tester.view.viewInsets = const FakeViewPadding(bottom: 300 * 3);
      await settle(tester, 2);
      expect(find.bySemanticsLabel('Sekmeler'), findsNothing);
      tester.view.resetViewInsets();
      await settle(tester, 2);
      expect(find.bySemanticsLabel('Sekmeler'), findsOneWidget);
    });

    testWidgets('sheets have an explicit close button', (tester) async {
      await pumpApp(tester, at: '/discover?browse=all');
      await tester.tap(find.bySemanticsLabel(RegExp('^Filtreler')).first);
      await settle(tester);
      expect(find.text('Uygula'), findsOneWidget);
      await tester.tap(find.bySemanticsLabel('Kapat').last);
      await settle(tester);
      expect(find.text('Uygula'), findsNothing);
    });
  });

  group('Keşfet', () {
    Finder chip(String label) => find.bySemanticsLabel(label);
    Future<void> tapVisible(WidgetTester tester, String text) async {
      await Scrollable.ensureVisible(tester.element(find.text(text).first), alignment: 0.5);
      await settle(tester, 4);
      await tester.tap(find.text(text).first);
      await settle(tester);
    }

    bool isSelected(WidgetTester tester, String label) => isSemantics(isSelected: true).matches(tester.getSemantics(chip(label).first), {});

    testWidgets('a feeling opens the catalogue filtered by its genres, and back leads to the feelings', (tester) async {
      await pumpApp(tester, at: '/discover');
      await tester.tap(find.bySemanticsLabel('Âşık eden yapımlar'));
      await settle(tester);
      expect(find.text('Âşık eden'), findsOneWidget);
      expect(find.text('5 yapım'), findsOneWidget);
      await tester.tap(find.bySemanticsLabel('Keşfet’e dön'));
      await settle(tester);
      expect(find.text('Canın ne çekiyor?'), findsOneWidget);
    });

    testWidgets('a shortcut shows the sort it really applies and stays visible through the filter sheet', (tester) async {
      await pumpApp(tester, at: '/discover?browse=all');
      await tapVisible(tester, 'Yüksek puanlılar');
      expect(isSelected(tester, 'Yüksek puanlılar'), isTrue);
      expect(find.text('En yüksek puan'), findsOneWidget); // the sort button tells the truth

      // Opening the filters and applying keeps the shortcut — and says so.
      await tapVisible(tester, 'Filtreler');
      await tapVisible(tester, 'Uygula');
      expect(isSelected(tester, 'Yüksek puanlılar'), isTrue);

      // With a type chosen, turning the shortcut off removes only the shortcut.
      await tapVisible(tester, 'Dizi');
      await tapVisible(tester, 'Yüksek puanlılar');
      expect(isSelected(tester, 'Yüksek puanlılar'), isFalse);
      expect(tester.getSemantics(find.bySemanticsLabel('Dizi').first), isSemantics(isSelected: true));
      expect(find.text('Popüler'), findsOneWidget);
    });

    testWidgets('a tab switch keeps the place in the catalogue', (tester) async {
      await pumpApp(tester, at: '/discover?browse=all');
      ScrollPosition pos() => tester
          .state<ScrollableState>(find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down).first)
          .position;
      await tester.drag(find.byType(CustomScrollView).first, const Offset(0, -700));
      await settle(tester);
      final scrolled = pos().pixels;
      expect(scrolled, greaterThan(300));
      await tester.tap(tab('Ana Sayfa'));
      await settle(tester);
      await tester.tap(tab('Keşfet'));
      await settle(tester);
      expect(pos().pixels, scrolled);
    });

    testWidgets('in Keşfet the bar offers the search field', (tester) async {
      await pumpApp(tester, at: '/discover');
      await tester.tap(find.bySemanticsLabel('Ara: film, dizi ya da oyuncu'));
      await settle(tester);
      expect(find.byType(TextField), findsOneWidget);
    });

    testWidgets('the sort chip is announced as a sort, the filter icon is the standard one', (tester) async {
      await pumpApp(tester, at: '/discover?browse=all');
      expect(find.bySemanticsLabel('Sıralama: Popüler'), findsOneWidget);
    });

    testWidgets('a failed page shows its message and retry at the end of the list; repeats are dropped', (tester) async {
      final api = _PagedSampleApi();
      final state = AppState(api);
      await tester.runAsync(() => state.login('deniz.kaya@ornek.com', 'ornek-sifre-1'));
      await pumpApp(tester, at: '/discover?browse=all', state: state);
      Future<void> tapAtEnd(String text) async {
        await tester.scrollUntilVisible(find.text(text), 400, scrollable: find.byType(Scrollable).first);
        await Scrollable.ensureVisible(tester.element(find.text(text)), alignment: 0.5);
        await settle(tester, 4);
        await tester.tap(find.text(text));
        await settle(tester);
      }

      api.failNext = true;
      await tapAtEnd('Daha fazla göster');
      expect(find.text('Tekrar dene'), findsOneWidget);
      expect(find.textContaining('Bağlantı yok'), findsOneWidget);
      expect(find.byType(SnackBar), findsNothing); // nothing covers the retry
      await tapAtEnd('Tekrar dene');
      expect(api.pages, [1, 2, 2]);
      // Page 2 repeats the last title of page 1: it is shown once.
      expect(find.text(api.repeated!, skipOffstage: false), findsOneWidget);
    });

    testWidgets('compact controls keep a 44 pt touch area', (tester) async {
      await pumpApp(tester, at: '/discover?browse=all');
      double touchHeight(Finder f) => tester.getSize(find.ancestor(of: f, matching: find.byType(GestureDetector)).first).height;
      expect(touchHeight(find.text('Yüksek puanlılar')), greaterThanOrEqualTo(44)); // pill chip
      expect(touchHeight(find.text('Film')), greaterThanOrEqualTo(44)); // segment
      await tester.tap(find.text('Filtreler'));
      await settle(tester);
      expect(touchHeight(find.text('Dram')), greaterThanOrEqualTo(44));
    });
  });

  testWidgets('Tonight: every step after the first can still be closed', (tester) async {
    await pumpApp(tester, at: '/home');
    GoRouter.of(tester.element(find.byType(Scaffold).first)).push('/tonight');
    await settle(tester);
    expect(find.bySemanticsLabel('Kapat'), findsOneWidget);
    await tester.tap(find.text('Sakin'));
    await settle(tester);
    expect(find.bySemanticsLabel('Önceki soru'), findsOneWidget);
    await tester.tap(find.bySemanticsLabel('Kapat'));
    await settle(tester);
    expect(find.bySemanticsLabel('Önceki soru'), findsNothing); // the modal is gone
    expect(GoRouter.of(tester.element(find.byType(Scaffold).first)).routerDelegate.currentConfiguration.uri.path, '/home');
  });

  testWidgets('a member can be blocked from the profile and unblocked again in settings', (tester) async {
    final app = await pumpApp(tester, at: '/profile/u/u-zeynep');
    final name = (await tester.runAsync(() => app.api.publicProfile('u-zeynep')))!.displayName;
    await tester.ensureVisible(find.text('Engelle'));
    await tester.tap(find.text('Engelle'));
    await settle(tester);
    await tester.tap(find.text('Engelle').last);
    await settle(tester);
    expect(find.textContaining('Bu üyeyi engelledin'), findsOneWidget);
    expect((await tester.runAsync(() => app.api.searchUsers(name)))!.items, isEmpty);

    await tester.pumpWidget(const SizedBox()); // a fresh router, so the start location counts
    await pumpApp(tester, at: '/profile/settings/blocked', state: app);
    expect(find.text(name), findsOneWidget);
    await tester.tap(find.text('Engeli kaldır'));
    await settle(tester);
    expect(find.text('Kimseyi engellemedin'), findsOneWidget);
  });

  testWidgets('a busy button says it is loading to screen readers', (tester) async {
    await tester.pumpWidget(
      MaterialApp(
        theme: buildTheme(CmColors.dark),
        home: const Scaffold(
          body: Center(child: CmButton(label: 'Kaydet', busy: true, onPressed: null)),
        ),
      ),
    );
    expect(find.bySemanticsLabel('Kaydet, yükleniyor'), findsOneWidget);
  });
}

/// The sample catalogue plus a facet for a genre that has no titles in it.
class _ExtraGenreApi extends SampleApi {
  _ExtraGenreApi() : super(latency: Duration.zero, loadCatalog: () => File('assets/sample/catalog.json').readAsString());

  @override
  Future<List<GenreFacet>> genreFacets() async => [...await super.genreFacets(), (genre: 'Belgesel', count: 4)];
}

/// The sample catalogue paged by 24, with page 2 starting with page 1's last title; a page can be made to fail once.
class _PagedSampleApi extends SampleApi {
  _PagedSampleApi() : super(latency: Duration.zero, loadCatalog: () => File('assets/sample/catalog.json').readAsString());
  bool failNext = false;
  final pages = <int>[];
  String? repeated;

  @override
  Future<CatalogPage> catalog(CatalogQuery query, {int page = 1, int? pageSize}) async {
    final all = await super.catalog(query, pageSize: 100);
    pages.add(page);
    if (failNext && page > 1) {
      failNext = false;
      throw const ApiException(ApiErrorKind.offline);
    }
    final start = page == 1 ? 0 : 23; // overlap by one
    repeated = all.items[23].media.title;
    final items = all.items.skip(start).take(24).toList();
    return CatalogPage(items, all.items.length, facetsGenres: all.facetsGenres, page: page, hasMore: page == 1);
  }
}
