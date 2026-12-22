import 'models.dart';

/// The CineMatch API surface the app needs, one method per REST endpoint the web uses.
/// `SampleApi` implements it with local sample data; an HTTP implementation can replace it without touching screens.
abstract interface class CineMatchApi {
  /// True while every answer comes from the on-device sample layer (shown to the user, never hidden).
  bool get isSample;

  // auth — POST /auth/login, /auth/register, /auth/refresh, /auth/logout, /auth/forgot-password, /auth/reset-password
  Future<SessionUser> login(String email, String password);

  /// The member of a session kept on this device (refresh token), or null when there is none or it has expired.
  Future<SessionUser?> restoreSession();

  /// Ends the session on the server (best effort) and forgets it on this device.
  Future<void> logout();

  /// Called once when a signed-in session can no longer be renewed (expired or revoked elsewhere).
  set onSessionExpired(void Function()? callback);
  Future<SessionUser> register(String email, String displayName, String password);
  Future<void> forgotPassword(String email);
  Future<void> resetPassword(String token, String newPassword);

  // account — PATCH /users/me, PUT /auth/password, GET /users/me/export, DELETE /users/me
  Future<SessionUser> updateDisplayName(String name);
  Future<void> changePassword(String current, String next);
  Future<String> exportData();
  Future<void> deleteAccount(String password);

  // onboarding — GET /onboarding/catalog, POST /onboarding/complete
  Future<List<MediaSummary>> onboardingCatalog();
  Future<void> completeOnboarding(Map<String, OnboardingPreference> selections);

  // GET /home
  Future<HomeFeed> homeFeed();

  // GET /catalog, /catalog/facets, /search
  Future<CatalogPage> catalog(CatalogQuery query, {int page = 1, int? pageSize});
  Future<List<GenreFacet>> genreFacets();

  /// Quick results: at most [searchLimit] titles (films and series) plus people.
  Future<SearchResults> search(String q);

  /// Every title matching [q], page by page (GET /catalog?q=…&sort=Relevance).
  Future<CatalogPage> searchTitles(String q, {int page = 1});

  // GET /media/{id}, /similar, /availability
  Future<MediaDetail> detail(String id);
  Future<List<Recommended>> similar(String id);
  Future<Availability> availability(String id);

  /// GET /media/{id}/trailer — null when the title has none (or the source could not say).
  Future<Trailer?> trailer(String id);

  /// GET /people/{id}
  Future<PersonDetail> person(String id);

  // interactions — POST /interactions; PUT/DELETE /media/{id}/rating
  Future<InteractionState> state(String mediaId);
  Future<InteractionState> interact(String mediaId, InteractionAction action, {required InteractionSource source});
  Future<InteractionState> rate(String mediaId, int? rating);

  // reviews — GET /media/{id}/reviews|community, PUT/DELETE /media/{id}/review, POST /reviews/{id}/report, GET /users/me/reviews
  Future<PageOf<Review>> reviews(String mediaId, {int page = 1});
  Future<CommunitySummary> community(String mediaId);
  Future<Review> saveReview(String mediaId, String body, bool containsSpoilers, {bool notSpoiler = false});
  Future<void> deleteReview(String mediaId);
  Future<void> reportReview(String reviewId, String reason);
  Future<PageOf<(Review, MediaSummary)>> myReviews({int page = 1});

  // GET /swipe?limit&exclude&type
  Future<SwipeBatch> swipeBatch(int limit, List<String> exclude, SwipeTypeFilter type);

  // POST /recommendations/tonight
  Future<TonightDecision> tonight(TonightChoices choices, List<String> exclude, int round);

  // GET /trends?window&type
  Future<TrendPage> trends(TrendWindow window, MediaType? type);

  // library — GET /library?view, /library/counts
  Future<PageOf<LibraryItem>> library(LibraryView view, {MediaType? type, int page = 1});
  Future<LibraryCounts> libraryCounts();

  // lists — /lists CRUD, /lists/membership/{mediaId}, /lists/{id}/items/{mediaId}
  Future<List<ListSummary>> lists({String? membershipFor});
  Future<ListDetail> listDetail(String id, {int page = 1});

  /// [isPublic] null keeps the visibility as it is (a new list starts private).
  Future<ListSummary> createList(String name, String? description, {bool? isPublic});
  Future<ListSummary> updateList(String id, String name, String? description, {bool? isPublic});
  Future<void> deleteList(String id);
  Future<bool> setListMembership(String listId, String mediaId, bool inList);

  // profile & social — GET /profile, /users/search, /users/me/following, /users/{id}; PUT/DELETE /users/{id}/follow
  Future<Profile> profile();
  Future<PageOf<UserCard>> searchUsers(String q, {int page = 1});
  Future<FollowingPage> following({int page = 1});
  Future<PublicProfile> publicProfile(String id);
  Future<bool> setFollow(String userId, bool follow);

  // safety — GET /users/me/blocked, PUT + DELETE /users/{id}/block, POST /users/{id}/report
  Future<List<BlockedUser>> blockedUsers();
  Future<void> blockUser(String userId);
  Future<void> unblockUser(String userId);
  Future<void> reportMember(String userId, String reason);

  // activity — GET /feed, /notifications, /notifications/unread-count; POST /notifications/seen
  Future<PageOf<FeedItem>> feed({int page = 1});
  Future<NotificationList> notifications();
  Future<int> unreadNotifications();
  Future<void> markNotificationsSeen();
}

class ApiException implements Exception {
  const ApiException(this.kind, [this.message, this.field]);
  final ApiErrorKind kind;
  final String? message;

  /// The request field a validation error is about (`currentPassword`, `newPassword`, `body`…), when known.
  final String? field;

  @override
  String toString() => 'ApiException($kind, $message)';
}

/// Page sizes, as the web client asks for them (each within the API's limit).
abstract final class PageSizes {
  static const reviews = 10;
  static const myReviews = 12;
  static const library = 24;
  static const listItems = 48;
  static const following = 24;
  static const userSearch = 20;
}

/// [signInRequired]: a guest (browsing without an account) used something that needs one.
enum ApiErrorKind { offline, notFound, invalidCredentials, validation, conflict, server, sessionExpired, rateLimited, signInRequired }

/// Most titles GET /search returns (the API clamps `limit` to 1…12).
const searchLimit = 12;

// ---- Tonight -----------------------------------------------------------------------------------------------------

enum Mood {
  calm('Sakin'),
  thrilling('Heyecanlı'),
  thoughtful('Düşünceli'),
  fun('Eğlenceli'),
  romantic('Romantik'),
  dark('Karanlık');

  const Mood(this.label);
  final String label;
}

enum TonightType {
  movie('Film'),
  tv('Dizi'),
  any('Fark etmez');

  const TonightType(this.label);
  final String label;
}

enum TonightTime { short, medium, any }

class TonightChoices {
  const TonightChoices({this.mood, this.type, this.time});
  final Mood? mood;
  final TonightType? type;
  final TonightTime? time;

  bool get isComplete => mood != null && type != null && time != null;

  TonightChoices copyWith({Mood? Function()? mood, TonightType? Function()? type, TonightTime? Function()? time}) => TonightChoices(
    mood: mood == null ? this.mood : mood(),
    type: type == null ? this.type : type(),
    time: time == null ? this.time : time(),
  );
}

enum Relaxation { runtime, rewatch, genre, era, mood }

class TonightPick {
  const TonightPick({
    required this.media,
    this.overview,
    this.matchPercent,
    required this.moodGenres,
    required this.tasteGenres,
    this.similarTitle,
    required this.fitsTime,
    required this.relaxed,
  });
  final MediaSummary media;
  final String? overview;
  final int? matchPercent;
  final List<String> moodGenres;
  final List<String> tasteGenres;
  final String? similarTitle;
  final bool fitsTime;
  final List<Relaxation> relaxed;
}

enum TonightStatus { decided, exhausted, empty }

class TonightDecision {
  const TonightDecision(this.status, this.pick, this.alternatives, {required this.canReroll});
  final TonightStatus status;
  final TonightPick? pick;
  final List<TonightPick> alternatives;
  final bool canReroll;
}
