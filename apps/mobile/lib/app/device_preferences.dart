import 'package:shared_preferences/shared_preferences.dart';

/// Small, non-secret settings kept on this device across launches (never tokens or personal data).
class DevicePreferences {
  DevicePreferences._(this._prefs);

  final SharedPreferences _prefs;

  static const _swipeTutorialSeen = 'swipe_tutorial_seen';
  static const _installed = 'installed';
  static const _openedOn = 'opened_on';
  static const _guest = 'browse_as_guest';

  static Future<DevicePreferences> load() async => DevicePreferences._(await SharedPreferences.getInstance());

  bool get swipeTutorialSeen => _prefs.getBool(_swipeTutorialSeen) ?? false;

  Future<void> setSwipeTutorialSeen(bool value) => _prefs.setBool(_swipeTutorialSeen, value);

  /// The person chose to look around without an account; the app then opens on Home instead of the welcome screen.
  bool get browseAsGuest => _prefs.getBool(_guest) ?? false;

  Future<void> setBrowseAsGuest(bool value) => _prefs.setBool(_guest, value);

  /// True for the first launch of a calendar day, once.
  Future<bool> takeFirstOpenOfDay(DateTime now) async {
    final day = '${now.year}-${now.month}-${now.day}';
    if (_prefs.getString(_openedOn) == day) return false;
    await _prefs.setString(_openedOn, day);
    return true;
  }

  /// True on the first launch after an install. Preferences go with the app; the iOS Keychain does not, so a
  /// reinstall would otherwise silently restore the previous install's session.
  bool get isFirstLaunch => !(_prefs.getBool(_installed) ?? false);

  Future<void> markInstalled() => _prefs.setBool(_installed, true);
}
