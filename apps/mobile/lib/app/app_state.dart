import 'package:flutter/material.dart';

import '../data/api.dart';
import '../data/models.dart';
import '../data/sample/sample_api.dart';
import 'device_preferences.dart';

/// App-wide state: the session, an optimistic cache of interaction states (so a toggle on one screen is reflected on
/// every other at once) and a [revision] that collection screens watch to reload after any change.
class AppState extends ChangeNotifier {
  AppState(this.api, {this.device}) {
    api.onSessionExpired = _sessionExpired;
  }

  final CineMatchApi api;

  /// Settings kept on this device across launches; absent in tests.
  final DevicePreferences? device;

  SessionUser? user;
  ThemeMode themeMode = ThemeMode.dark;
  int revision = 0;
  final Map<String, InteractionState> _states = {};

  /// Search terms on this device (Keşfet › Ara).
  final List<String> recentSearches = [];

  /// The swipe gesture guide was finished or skipped on this device; afterwards it opens only from "Nasıl kullanılır?".
  bool get swipeTutorialSeen => _swipeTutorialSeen ??= device?.swipeTutorialSeen ?? false;
  set swipeTutorialSeen(bool value) {
    _swipeTutorialSeen = value;
    device?.setSwipeTutorialSeen(value);
  }

  bool? _swipeTutorialSeen;

  /// Why the member is on the welcome screen without having signed out: the session expired, or the server could not
  /// be reached while restoring it (the session is then kept for the next try).
  String? sessionNotice;
  bool serverUnreachable = false;

  bool get signedIn => user != null;

  /// Browsing without an account ("Hesapsız göz at"): Home, Keşfet, search, trends, title and person pages and
  /// "Bu akşam" work; the library, swipe, lists, ratings and everything social ask for an account.
  bool get guest => user == null && (_guest ??= device?.browseAsGuest ?? false);
  bool? _guest;

  void continueAsGuest() {
    _guest = true;
    device?.setBrowseAsGuest(true);
    sessionNotice = null;
    _changed();
  }

  /// Thrown before anything is sent or changed on screen, so a guest's tap never flashes a state it cannot keep.
  void _requireMember() {
    if (!signedIn) throw const ApiException(ApiErrorKind.signInRequired, 'Bunun için bir hesap gerekli.');
  }

  bool get needsOnboarding => user != null && !user!.onboardingCompleted;

  bool get offlineSimulated => api is SampleApi && (api as SampleApi).offline;

  void setOfflineSimulated(bool value) {
    if (api case final SampleApi sample) {
      sample.offline = value;
      _changed();
    }
  }

  void setThemeMode(ThemeMode mode) {
    themeMode = mode;
    notifyListeners();
  }

  void _changed() {
    revision++;
    notifyListeners();
  }

  // ---- session ---------------------------------------------------------------------------------------------------

  Future<void> login(String email, String password) async {
    user = await api.login(email, password);
    sessionNotice = null;
    serverUnreachable = false;
    _states.clear();
    _changed();
  }

  Future<void> register(String email, String name, String password) async {
    user = await api.register(email, name, password);
    sessionNotice = null;
    serverUnreachable = false;
    _states.clear();
    _changed();
  }

  Future<void> completeOnboarding(Map<String, OnboardingPreference> selections) async {
    await api.completeOnboarding(selections);
    user = user?.copyWith(onboardingCompleted: true);
    _states.clear();
    _changed();
  }

  /// Onboarding may be skipped ("Şimdilik atla"): an empty submission, as on the web; recommendations then start
  /// from popularity.
  Future<void> skipOnboarding() => completeOnboarding(const {});

  Future<void> updateDisplayName(String name) async {
    user = await api.updateDisplayName(name);
    _changed();
  }

  /// Restores a session kept on this device. Offline is not a sign-out: the stored session waits for [restoreSession]
  /// again.
  Future<void> restoreSession() async {
    try {
      final restored = await api.restoreSession();
      serverUnreachable = false;
      if (restored != null) {
        user = restored;
        sessionNotice = null;
      }
    } on ApiException catch (e) {
      serverUnreachable = e.kind == ApiErrorKind.offline || e.kind == ApiErrorKind.server;
      sessionNotice = serverUnreachable ? 'Sunucuya ulaşılamadı. Bağlantını kontrol edip tekrar dene.' : null;
    }
    _changed();
  }

  Future<void> signOut() async {
    await api.logout();
    _forgetMember();
    // Signing out is a deliberate goodbye: back to the welcome screen, not into guest browsing.
    _guest = false;
    device?.setBrowseAsGuest(false);
    _changed();
  }

  void _sessionExpired() {
    if (user == null) return;
    _forgetMember();
    sessionNotice = 'Oturumun sona erdi. Devam etmek için yeniden giriş yap.';
    _changed();
  }

  /// Everything personal kept in memory; device settings (theme, swipe guide) stay.
  void _forgetMember() {
    user = null;
    _states.clear();
    recentSearches.clear();
  }

  Future<void> deleteAccount(String password) async {
    await api.deleteAccount(password);
    await signOut();
  }

  // ---- interactions ----------------------------------------------------------------------------------------------

  InteractionState stateOf(String mediaId) => _states[mediaId] ?? InteractionState.empty;

  bool knows(String mediaId) => _states.containsKey(mediaId);

  /// Seeds the cache from a server answer without counting as a change.
  void remember(String mediaId, InteractionState state) {
    if (_states[mediaId] == null) _states[mediaId] = state;
  }

  Future<void> loadState(String mediaId) async {
    final s = await api.state(mediaId);
    _states[mediaId] = s;
    notifyListeners();
  }

  /// Optimistic: the UI changes at once; if the call fails the previous state comes back and the error is rethrown.
  Future<void> interact(String mediaId, InteractionAction action, {required InteractionSource source}) async {
    _requireMember();
    final previous = stateOf(mediaId);
    _states[mediaId] = SampleApi.applyAction(previous, action);
    notifyListeners();
    try {
      _states[mediaId] = await api.interact(mediaId, action, source: source);
      _changed();
    } catch (_) {
      _states[mediaId] = previous;
      notifyListeners();
      rethrow;
    }
  }

  Future<void> rate(String mediaId, int? rating) async {
    _requireMember();
    final previous = stateOf(mediaId);
    _states[mediaId] = previous.copyWith(rating: () => rating, isWatched: rating != null ? true : previous.isWatched);
    notifyListeners();
    try {
      _states[mediaId] = await api.rate(mediaId, rating);
      _changed();
    } catch (_) {
      _states[mediaId] = previous;
      notifyListeners();
      rethrow;
    }
  }

  /// Runs any other mutation (lists, follows, reviews) and lets collection screens reload.
  Future<T> mutate<T>(Future<T> Function(CineMatchApi api) call) async {
    _requireMember();
    final result = await call(api);
    _changed();
    return result;
  }

  void addRecentSearch(String q) {
    final t = q.trim();
    if (t.length < 2) return;
    recentSearches
      ..remove(t)
      ..insert(0, t);
    if (recentSearches.length > 6) recentSearches.removeLast();
    notifyListeners();
  }

  /// Notifications were opened: screens that show the unread count read it again.
  void notificationsSeen() {
    revision++;
    notifyListeners();
  }
}

class AppScope extends InheritedNotifier<AppState> {
  const AppScope({super.key, required AppState state, required super.child}) : super(notifier: state);

  /// Rebuilds the caller whenever the app state changes.
  static AppState of(BuildContext context) => context.dependOnInheritedWidgetOfExactType<AppScope>()!.notifier!;

  /// For callbacks: no rebuild dependency.
  static AppState read(BuildContext context) => context.getInheritedWidgetOfExactType<AppScope>()!.notifier!;
}
