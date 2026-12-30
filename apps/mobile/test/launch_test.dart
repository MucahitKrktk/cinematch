import 'dart:async';

import 'package:cinematch_mobile/app/launch.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  Widget app(String value, String? link) => MaterialApp(home: Text('$value ${link ?? 'no link'}'));

  Finder opening() => find.byType(LaunchView);

  testWidgets('the projector turns once, then its lens opens onto the app', (tester) async {
    await tester.pumpWidget(LaunchGate<String>(prepare: () async => 'ready', builder: app));
    expect(opening(), findsOneWidget);
    expect(find.bySemanticsLabel('CineMatch açılıyor'), findsOneWidget);
    // The app is built behind it, unseen and untouchable, until the turn is over.
    for (var i = 0; i < 10; i++) {
      await tester.pump(const Duration(milliseconds: 100));
    }
    expect(find.text('ready no link'), findsOneWidget);
    expect(find.text('ready no link').hitTestable(), findsNothing);
    for (var i = 0; i < 20; i++) {
      await tester.pump(const Duration(milliseconds: 100));
    }
    expect(opening(), findsNothing);
    expect(find.text('ready no link').hitTestable(), findsOneWidget);
  });

  testWidgets('a later launch of the day opens at once, without the turn', (tester) async {
    await tester.pumpWidget(LaunchGate<String>(prepare: () async => 'ready', brief: () async => true, builder: app));
    for (var i = 0; i < 9; i++) {
      await tester.pump(const Duration(milliseconds: 100));
    }
    expect(opening(), findsNothing);
    expect(find.text('ready no link').hitTestable(), findsOneWidget);
  });

  testWidgets('it keeps turning until the app is ready', (tester) async {
    final ready = Completer<String>();
    await tester.pumpWidget(LaunchGate<String>(prepare: () => ready.future, builder: app));
    for (var i = 0; i < 60; i++) {
      await tester.pump(const Duration(milliseconds: 100));
    }
    expect(opening(), findsOneWidget);
    expect(tester.hasRunningAnimations, isTrue);
    ready.complete('ready');
    await tester.pumpAndSettle();
    expect(find.text('ready no link'), findsOneWidget);
    expect(opening(), findsNothing);
  });

  testWidgets('a tap skips it', (tester) async {
    await tester.pumpWidget(LaunchGate<String>(prepare: () async => 'ready', builder: app));
    for (var i = 0; i < 5; i++) {
      await tester.pump(const Duration(milliseconds: 100));
    }
    await tester.tapAt(const Offset(200, 200));
    for (var i = 0; i < 9; i++) {
      await tester.pump(const Duration(milliseconds: 100));
    }
    expect(opening(), findsNothing);
  });

  testWidgets('reduced motion fades straight into the app', (tester) async {
    tester.platformDispatcher.accessibilityFeaturesTestValue = const FakeAccessibilityFeatures(disableAnimations: true);
    addTearDown(tester.platformDispatcher.clearAccessibilityFeaturesTestValue);
    await tester.pumpWidget(LaunchGate<String>(prepare: () async => 'ready', builder: app));
    for (var i = 0; i < 5; i++) {
      await tester.pump(const Duration(milliseconds: 100));
    }
    expect(opening(), findsNothing);
    expect(find.text('ready no link'), findsOneWidget);
  });

  testWidgets('a deep link that arrives during launch becomes the start location', (tester) async {
    final ready = Completer<String>();
    await tester.pumpWidget(LaunchGate<String>(prepare: () => ready.future, builder: app));
    await tester.binding.defaultBinaryMessenger.handlePlatformMessage(
      'flutter/navigation',
      const JSONMethodCodec().encodeMethodCall(
        const MethodCall('pushRouteInformation', {'location': 'cinematch://app/reset-password#token=abc', 'state': null}),
      ),
      (_) {},
    );
    ready.complete('ready');
    await tester.pumpAndSettle();
    expect(find.text('ready /reset-password#token=abc'), findsOneWidget);
  });
}
