import 'package:cinematch_mobile/app/app_state.dart';
import 'package:cinematch_mobile/data/http/http_api.dart';
import 'package:cinematch_mobile/data/http/token_store.dart';
import 'package:cinematch_mobile/data/http/transport.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'fake_server.dart';
import 'support.dart';

/// Scrolls [finder] to the middle of its scroll view: clear of the page bar on top and the floating tab bar below.
Future<void> centre(WidgetTester tester, Finder finder) async {
  await Scrollable.ensureVisible(tester.element(finder), alignment: 0.5);
  await settle(tester, 4);
}

/// Screens over the real API client, answered by a scripted server (no network).
void main() {
  late FakeServer server;
  late AppState app;

  Map<String, Object?> member(int i, {bool following = true}) => {
    'id': 'u$i',
    'displayName': 'Üye $i',
    'followerCount': i,
    'isFollowing': following,
  };

  setUp(() {
    server = FakeServer();
    server.routes['POST /auth/login'] = (_) => json(auth('at-1'), setCookie: rtCookie);
    app = AppState(HttpApi('http://localhost:5080/api/v1', tokens: MemoryRefreshTokenStore(), transport: server.call));
  });

  Future<void> signIn(WidgetTester tester) => tester.runAsync(() => app.login('deniz@ornek.com', 'sifre-1234'));

  testWidgets('settings: a new display name is saved and shown; password errors land under their field', (tester) async {
    await signIn(tester);
    server.routes['PATCH /users/me'] = (r) =>
        json({'id': 'u1', 'email': 'deniz@ornek.com', 'displayName': 'Deniz K.', 'onboardingCompleted': true});
    await pumpApp(tester, at: '/profile/settings', state: app);

    await tester.enterText(find.byType(TextField).first, 'Deniz K.');
    await tester.tap(find.text('Kaydet'));
    await settle(tester);
    expect(app.user?.displayName, 'Deniz K.');
    expect(find.text('Adın güncellendi.'), findsOneWidget);

    final row = find.text('Şifreyi değiştir').first;
    await centre(tester, row);
    // The "Adın güncellendi." message sits above the tab bar; it is dismissed before reaching for the row.
    tester.state<ScaffoldMessengerState>(find.byType(ScaffoldMessenger).first).removeCurrentSnackBar();
    await settle(tester);
    await tester.tap(row);
    await settle(tester);
    final fields = find.byType(TextField);
    Future<void> submit(String current, String next) async {
      await tester.enterText(fields.at(fields.evaluate().length - 3), current);
      await tester.enterText(fields.at(fields.evaluate().length - 2), next);
      await tester.enterText(fields.last, next);
      await tester.tap(find.text('Şifreyi değiştir').last);
      await settle(tester);
    }

    server.routes['PUT /auth/password'] = (_) => json({
      'errors': {
        'currentPassword': ['The password is incorrect.'],
      },
    }, status: 400);
    await submit('yanlis-sifre', 'Yeni-sifre-1');
    expect(find.text('Mevcut şifren hatalı.'), findsOneWidget);
    expect(find.textContaining('incorrect'), findsNothing); // server text is never shown

    server.routes['PUT /auth/password'] = (_) => json({
      'errors': {
        'newPassword': ['The new password must differ from the current one.'],
      },
    }, status: 400);
    await submit('Eski-sifre-1', 'Eski-sifre-1');
    final error = tester.getRect(find.textContaining('mevcut şifreden farklı'));
    expect(error.top, greaterThan(tester.getRect(find.text('Yeni şifre').last).top));
    expect(error.top, lessThan(tester.getRect(find.text('Yeni şifre (tekrar)').last).top));
    expect(app.signedIn, isTrue);
  });

  testWidgets('following: one page at a time with the server totals; follow state comes from the server', (tester) async {
    await signIn(tester);
    server.routes['GET /users/me/following'] = (r) {
      final page = int.parse(r.uri.queryParameters['page']!);
      return json({
        'items': [for (var i = (page - 1) * 3 + 1; i <= page * 3; i++) member(i)],
        'page': page,
        'pageSize': 24,
        'totalCount': 6,
        'hasMore': page < 2,
        'followerCount': 2,
        'followingCount': 6,
      });
    };
    await pumpApp(tester, at: '/profile/following', state: app);
    expect(find.text('Üye 3', skipOffstage: false), findsOneWidget);
    expect(find.text('Üye 4', skipOffstage: false), findsNothing);
    // The following total, not the 3 loaded.
    expect(find.textContaining('6 takip ettiğin', findRichText: true, skipOffstage: false), findsOneWidget);

    // Reaching the end loads the next page by itself; the button is there for when it has not yet.
    final more = find.text('Daha fazla göster');
    await centre(tester, more);
    if (more.evaluate().isNotEmpty) await tester.tap(more);
    await settle(tester);
    expect(find.text('Üye 6', skipOffstage: false), findsOneWidget);
    expect(server.to('/users/me/following').map((r) => r.uri.queryParameters['page']), ['1', '2']);

    // Unfollow: the server says the member is still followed (e.g. a race elsewhere) — its answer wins.
    server.routes['DELETE /users/u1/follow'] = (_) => json({'userId': 'u1', 'isFollowing': true, 'followerCount': 1});
    final first = find.bySemanticsLabel(RegExp('^Üye 1 takip ediliyor')).first;
    await centre(tester, first);
    await tester.tap(first);
    await settle(tester);
    expect(server.to('/users/u1/follow').single.method, 'DELETE');
    expect(find.bySemanticsLabel(RegExp('^Üye 1 takip ediliyor')), findsWidgets);
    expect(find.bySemanticsLabel(RegExp('^Üye 1 adlı üyeyi takip et')), findsNothing);
  });

  testWidgets('forgot password with the real API explains the web link steps, without a sample shortcut', (tester) async {
    server.routes['POST /auth/forgot-password'] = (_) => const HttpResponseData(202, '');
    await pumpApp(tester, at: '/forgot-password', state: app);
    await tester.enterText(find.byType(TextField), 'deniz@ornek.com');
    await tester.tap(find.text('Bağlantı gönder'));
    await settle(tester);
    expect(find.textContaining('CineMatch web sitesinde açılır'), findsOneWidget);
    expect(find.textContaining('yeni şifrenle giriş yap', skipOffstage: false), findsOneWidget);
    expect(find.text('Sıfırlama ekranını aç (örnek)'), findsNothing);
  });

  testWidgets('Keşfet sends the sort it shows, even "Popüler" on a shortcut whose own order is by rating', (tester) async {
    await signIn(tester);
    server.routes['GET /catalog/facets'] = (_) => json({'genres': [], 'languages': [], 'countries': []});
    server.routes['GET /catalog'] = (r) => json({
      'items': [],
      'page': 1,
      'pageSize': 24,
      'totalCount': 0,
      'hasMore': false,
      'sort': r.uri.queryParameters['sort'] ?? 'Rating',
      'personalized': false,
      'person': null,
    });
    await pumpApp(tester, at: '/discover?preset=top-rated', state: app);
    expect(server.to('/catalog').last.uri.queryParameters, containsPair('collection', 'top-rated'));
    expect(server.to('/catalog').last.uri.queryParameters, containsPair('sort', 'Rating'));
    expect(find.text('En yüksek puan'), findsOneWidget);

    await tester.tap(find.text('En yüksek puan'));
    await settle(tester);
    await tester.tap(find.text('Popüler').last);
    await settle(tester);
    expect(server.to('/catalog').last.uri.queryParameters, containsPair('sort', 'Popularity'));
    expect(server.to('/catalog').last.uri.queryParameters, containsPair('collection', 'top-rated'));
  });
}
