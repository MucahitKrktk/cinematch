/// Where the app's data comes from, fixed at build time:
///
///   --dart-define=API_BASE_URL=http://localhost:5080/api/v1   the CineMatch API (needed unless DEMO)
///   --dart-define=DEMO=true                                    on-device sample data, signed in as the sample member
///
/// "localhost" is the device itself: it reaches the Mac's API from the iOS Simulator only. The Android emulator sees
/// the Mac as 10.0.2.2; a physical phone needs the Mac's LAN address (and the API listening on it).
abstract final class AppConfig {
  static const demo = bool.fromEnvironment('DEMO');
  static const apiBaseUrl = String.fromEnvironment('API_BASE_URL');
}
