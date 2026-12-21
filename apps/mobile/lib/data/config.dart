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

  /// --dart-define=WEB_BASE_URL=https://…  the public web site, for share links. Left out, it is the API's own origin
  /// (in production the site and its /api share one address); in DEMO there is no site, so nothing can be shared.
  static const _webBaseUrl = String.fromEnvironment('WEB_BASE_URL');

  static String? get webBaseUrl {
    if (_webBaseUrl.isNotEmpty) return _webBaseUrl.replaceFirst(RegExp(r'/+$'), '');
    final api = Uri.tryParse(apiBaseUrl);
    return api == null || !api.hasScheme || api.host.isEmpty ? null : api.origin;
  }

  /// --dart-define=CONTACT_EMAIL=…  where members write about their data (the web's VITE_CONTACT_EMAIL); shown in the
  /// legal texts when set. A public release needs it.
  static const contactEmail = String.fromEnvironment('CONTACT_EMAIL');

  /// The web address of a shared list (`/liste/{id}`), or null when no site is known.
  static String? sharedListUrl(String listId) => webBaseUrl == null ? null : '$webBaseUrl/liste/$listId';
}
