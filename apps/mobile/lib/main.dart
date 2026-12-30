import 'dart:async';

import 'core/artwork_store.dart';
import 'core/widgets/states.dart';
import 'features/auth/guest.dart';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:go_router/go_router.dart';

import 'app/app_state.dart';
import 'app/device_preferences.dart';
import 'app/launch.dart';
import 'app/router.dart';
import 'core/theme/theme.dart';
import 'core/theme/tokens.dart';
import 'core/widgets/glass.dart';
import 'core/theme/typography.dart';
import 'data/api.dart';
import 'data/config.dart';
import 'data/http/http_api.dart';
import 'data/http/token_store.dart';
import 'data/sample/sample_api.dart';

/// Data source (see [AppConfig]): `--dart-define=API_BASE_URL=…` for the real API, or `--dart-define=DEMO=true` for the
/// on-device sample, signed in as the sample member. Without either the app explains how to start it.
const _start = String.fromEnvironment('START', defaultValue: '/home');

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  SystemChrome.setEnabledSystemUIMode(SystemUiMode.edgeToEdge);
  SystemChrome.setSystemUIOverlayStyle(
    const SystemUiOverlayStyle(systemNavigationBarColor: Colors.transparent, systemNavigationBarContrastEnforced: false),
  );
  final CineMatchApi api;
  if (AppConfig.demo) {
    api = SampleApi();
  } else if (AppConfig.apiBaseUrl.isNotEmpty) {
    api = HttpApi(AppConfig.apiBaseUrl, tokens: SecureRefreshTokenStore());
  } else {
    runApp(const _NotConfigured());
    return;
  }
  runApp(
    LaunchGate(
      prepare: () => _prepare(api),
      brief: () async => !await (await DevicePreferences.load()).takeFirstOpenOfDay(DateTime.now()),
      builder: (ready, link) => CineMatchApp(state: ready.$1, initialLocation: link ?? _start, materials: ready.$2),
    ),
  );
}

Future<(AppState, MaterialPreferences)> _prepare(CineMatchApi api) async {
  final device = await DevicePreferences.load();
  if (device.isFirstLaunch) {
    await SecureRefreshTokenStore().clear();
    await device.markInstalled();
  }
  final app = AppState(api, device: device);
  final materials = MaterialPreferences();
  await materials.start();
  await GlassLens.load();
  Timer(const Duration(seconds: 20), () => unawaited(ArtworkStore.shared.trim()));
  if (AppConfig.demo) {
    await app.login('deniz.kaya@ornek.com', 'ornek-sifre-1');
  } else {
    await app.restoreSession();
  }
  return (app, materials);
}

/// Shown when the build names no data source; never falls back to sample data on its own.
class _NotConfigured extends StatelessWidget {
  const _NotConfigured();

  @override
  Widget build(BuildContext context) => MaterialApp(
    debugShowCheckedModeBanner: false,
    theme: buildTheme(CmColors.dark),
    home: Builder(
      builder: (context) {
        final c = context.cm;
        return Scaffold(
          body: SafeArea(
            child: ListView(
              padding: const EdgeInsets.all(Space.gutter),
              children: [
                Text('API adresi tanımlı değil', style: CmType.display(28, color: c.fg)),
                const SizedBox(height: 12),
                Text(
                  'Uygulamayı CineMatch API adresiyle başlat:\n'
                  'flutter run --dart-define=API_BASE_URL=http://localhost:5080/api/v1\n\n'
                  'Örnek veriyle denemek için: --dart-define=DEMO=true',
                  style: CmType.body(c.fgMuted, size: 15),
                ),
              ],
            ),
          ),
        );
      },
    ),
  );
}

class CineMatchApp extends StatefulWidget {
  const CineMatchApp({super.key, required this.state, this.initialLocation = '/home', this.materials});
  final AppState state;

  /// System material preferences (Reduce Transparency); tests may omit it.
  final MaterialPreferences? materials;
  final String initialLocation;

  @override
  State<CineMatchApp> createState() => _CineMatchAppState();
}

class _CineMatchAppState extends State<CineMatchApp> {
  late final GoRouter _router = buildRouter(widget.state, initialLocation: widget.initialLocation);

  @override
  void initState() {
    super.initState();
    // A guest's members-only action anywhere in the app opens the sign-in sheet instead of an error message.
    onSignInRequired = showSignInSheet;
  }

  @override
  void dispose() {
    _router.dispose();
    super.dispose();
  }

  late final MaterialPreferences _materials = widget.materials ?? MaterialPreferences();

  @override
  Widget build(BuildContext context) => MaterialPreferencesScope(
    preferences: _materials,
    child: AppScope(
      state: widget.state,
      child: ListenableBuilder(
        listenable: widget.state,
        builder: (context, _) => MaterialApp.router(
          title: 'CineMatch',
          debugShowCheckedModeBanner: false,
          theme: buildTheme(CmColors.light),
          darkTheme: buildTheme(CmColors.dark),
          themeMode: widget.state.themeMode,
          locale: const Locale('tr', 'TR'),
          supportedLocales: const [Locale('tr', 'TR')],
          localizationsDelegates: GlobalMaterialLocalizations.delegates,
          routerConfig: _router,
          // The status bar follows the theme unless something on top asks otherwise (`OverStill`).
          builder: (context, child) => AnnotatedRegion<SystemUiOverlayStyle>(
            value: context.cm.isDark ? SystemUiOverlayStyle.light : SystemUiOverlayStyle.dark,
            child: child!,
          ),
        ),
      ),
    ),
  );
}
