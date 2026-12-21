import 'dart:async';

import 'package:cinematch_mobile/app/launch.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  Widget app(String value, String? link) => MaterialApp(home: Text('$value ${link ?? 'no link'}'));

  testWidgets('the launch view stays until the app is ready; progress shows only when that takes long', (tester) async {
    final ready = Completer<String>();
    await tester.pumpWidget(LaunchGate<String>(prepare: () => ready.future, builder: app));
    expect(find.byType(LaunchView), findsOneWidget);
    expect(find.byType(CircularProgressIndicator), findsNothing);
    await tester.pump(const Duration(seconds: 2));
    expect(find.byType(CircularProgressIndicator), findsOneWidget);

    ready.complete('ready');
    // Still there while the app's first frames are built and it fades in.
    await tester.pump();
    expect(find.byType(LaunchView), findsOneWidget);
    await tester.pumpAndSettle();
    expect(find.text('ready no link'), findsOneWidget);
    expect(find.byType(LaunchView), findsNothing);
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
