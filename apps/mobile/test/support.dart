import 'dart:io';

import 'package:cinematch_mobile/app/app_state.dart';
import 'package:cinematch_mobile/data/api.dart';
import 'package:cinematch_mobile/data/models.dart';
import 'package:cinematch_mobile/data/sample/sample_api.dart';
import 'package:cinematch_mobile/main.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

/// Sample API over the real catalog asset, without artificial latency.
SampleApi sampleApi({Duration latency = Duration.zero}) =>
    SampleApi(latency: latency, loadCatalog: () => File('assets/sample/catalog.json').readAsString());

Future<AppState> signedInState({bool onboarded = true}) async {
  final app = AppState(sampleApi());
  if (onboarded) {
    await app.login('deniz.kaya@ornek.com', 'ornek-sifre-1');
  } else {
    await app.register('yeni@ornek.com', 'Yeni Üye', 'sifre1234');
  }
  return app;
}

Future<String> idOf(CineMatchApi api, String title) async =>
    (await api.catalog(const CatalogQuery(), pageSize: 100)).items.firstWhere((r) => r.media.title == title).media.id;

Future<AppState> pumpApp(
  WidgetTester tester, {
  String at = '/home',
  Size size = const Size(390, 844),
  double textScale = 1,
  AppState? state,
}) async {
  tester.view.physicalSize = size * 3;
  tester.view.devicePixelRatio = 3;
  tester.platformDispatcher.textScaleFactorTestValue = textScale;
  addTearDown(tester.view.reset);
  addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
  final app = state ?? await tester.runAsync(signedInState);
  await tester.pumpWidget(CineMatchApp(state: app!, initialLocation: at));
  await settle(tester);
  return app;
}

/// Lets loaders finish without waiting for endless animations (shimmer, hero carousel).
Future<void> settle(WidgetTester tester, [int frames = 12]) async {
  for (var i = 0; i < frames; i++) {
    await tester.pump(const Duration(milliseconds: 100));
  }
}

Finder tab(String name) => find.bySemanticsLabel(RegExp('^$name, sekme'));
