// Data contracts mirroring the CineMatch API (apps/web/src/**/api/*.ts zod schemas). Field names match the JSON.

/// One page of a paged API answer (`items`, `page`, `totalCount`, `hasMore`).
class PageOf<T> {
  const PageOf(this.items, {this.page = 1, required this.totalCount, this.hasMore = false});
  final List<T> items;
  final int page;

  /// Every matching record on the server, not just the ones loaded so far.
  final int totalCount;
  final bool hasMore;

  /// Slices a complete in-memory list (the sample layer) the way the API pages.
  static PageOf<T> slice<T>(List<T> all, int page, int pageSize) {
    final start = (page - 1) * pageSize;
    return PageOf(all.skip(start).take(pageSize).toList(), page: page, totalCount: all.length, hasMore: start + pageSize < all.length);
  }
}

enum MediaType {
  movie('Movie', 'Film'),
  tvShow('TvShow', 'Dizi');

  const MediaType(this.api, this.label);
  final String api;
  final String label;

  static MediaType parse(String v) => v == 'TvShow' ? tvShow : movie;
}

class Rating {
  const Rating(this.source, this.value);
  final String source;
  final double value;

  factory Rating.fromJson(Map<String, dynamic> j) => Rating(j['source'] as String, (j['value'] as num).toDouble());
}

class MediaSummary {
  const MediaSummary({
    required this.id,
    required this.type,
    required this.title,
    this.year,
    this.runtimeMinutes,
    this.posterUrl,
    this.posterSmallUrl,
    this.backdropUrl,
    this.backdropSmallUrl,
    this.tagline,
    this.genres = const [],
    this.rating,
  });

  final String id;
  final MediaType type;
  final String title;
  final int? year;
  final int? runtimeMinutes;
  final String? posterUrl;
  final String? posterSmallUrl;
  final String? backdropUrl;
  final String? backdropSmallUrl;

  /// The still for a full screen: a 1280 px backdrop cropped to a tall phone would be enlarged about 3.5 times.
  String? get stillUrl => backdropUrl?.replaceFirst('/w1280/', '/original/') ?? posterUrl;
  final String? tagline;
  final List<String> genres;
  final Rating? rating;

  factory MediaSummary.fromJson(Map<String, dynamic> j) => MediaSummary(
    id: j['id'] as String,
    type: MediaType.parse(j['type'] as String),
    title: j['title'] as String,
    year: j['year'] as int?,
    runtimeMinutes: j['runtimeMinutes'] as int?,
    posterUrl: j['posterUrl'] as String?,
    posterSmallUrl: j['posterSmallUrl'] as String?,
    backdropUrl: j['backdropUrl'] as String?,
    backdropSmallUrl: j['backdropSmallUrl'] as String?,
    tagline: j['tagline'] as String?,
    genres: (j['genres'] as List? ?? const []).cast<String>(),
    rating: j['rating'] == null ? null : Rating.fromJson(j['rating'] as Map<String, dynamic>),
  );
}

enum MatchConfidence { none, low, medium, high }

enum ReasonKind { tasteMatch, exploration, highlyRated, popular, becauseYouLiked }

class RecommendationReason {
  const RecommendationReason(this.kind, {this.genres = const [], this.similarTitle, this.likedTitles = const []});
  final ReasonKind kind;
  final List<String> genres;
  final String? similarTitle;

  /// [ReasonKind.becauseYouLiked] only: the one or two liked titles behind it.
  final List<String> likedTitles;
}

class Match {
  const Match(this.percent, this.confidence, this.reason);

  /// Rows that carry only the percentage (Home, catalog, lists): the API sends no confidence or reason there.
  const Match.percentOnly(this.percent) : confidence = MatchConfidence.none, reason = null;
  final int percent;
  final MatchConfidence confidence;
  final RecommendationReason? reason;
}

/// A title with the viewer's match (Home rows, similar titles, swipe cards, grids).
class Recommended {
  const Recommended(this.media, this.match, {this.overview});
  final MediaSummary media;
  final Match match;
  final String? overview;
}

class RankedMedia {
  const RankedMedia(this.media, this.rank);
  final MediaSummary media;
  final int rank;
}

class DiscoveryCollection {
  const DiscoveryCollection(this.key, this.label, this.imageUrl);
  final String key;
  final String label;
  final String? imageUrl;
}

/// Why a title is tonight's pick: it waits on the list, it was called "bana göre", or the engine suggests it.
enum HomePickSource { watchlist, taste, recommendation }

class HomePick {
  const HomePick(this.media, this.match, this.source);
  final MediaSummary media;
  final Match match;
  final HomePickSource source;
}

class HomeFeed {
  const HomeFeed({
    this.today = const [],
    required this.featured,
    required this.recommendations,
    required this.trending,
    required this.collections,
    required this.watchlist,
    this.listed = const {},
  });

  /// What everyone is watching today: a handful of films and series.
  final List<MediaSummary> today;

  /// Tonight's picks, best first: the list, then liked but unseen titles, then recommendations.
  final List<HomePick> featured;
  final List<Recommended> recommendations;
  final List<RankedMedia> trending;
  final List<DiscoveryCollection> collections;
  final List<MediaSummary> watchlist;

  /// Ids of the titles above that are on the member's list.
  final Set<String> listed;
}

enum CreditRole {
  cast('Cast', 'Oyuncu'),
  director('Director', 'Yönetmen'),
  writer('Writer', 'Senarist'),
  creator('Creator', 'Yaratıcı'),
  producer('Producer', 'Yapımcı'),
  composer('Composer', 'Besteci');

  const CreditRole(this.api, this.label);
  final String api;
  final String label;

  static CreditRole parse(String v) => values.firstWhere((r) => r.api == v, orElse: () => cast);
}

class Credit {
  const Credit({required this.personId, required this.name, required this.role, this.character, this.profileUrl});
  final String personId;
  final String name;
  final CreditRole role;
  final String? character;
  final String? profileUrl;

  factory Credit.fromJson(Map<String, dynamic> j) => Credit(
    personId: j['personId'] as String,
    name: j['name'] as String,
    role: CreditRole.parse(j['role'] as String),
    character: j['character'] as String?,
    profileUrl: j['profileUrl'] as String?,
  );
}

class MediaDetail {
  const MediaDetail({
    required this.summary,
    this.originalTitle,
    this.overview,
    this.voteCount,
    this.credits = const [],
    this.externalIds = const {},
    required this.match,
  });

  final MediaSummary summary;
  final String? originalTitle;
  final String? overview;
  final int? voteCount;
  final List<Credit> credits;
  final Map<String, String> externalIds;
  final Match match;

  String get id => summary.id;

  factory MediaDetail.fromJson(Map<String, dynamic> j, Match match) => MediaDetail(
    summary: MediaSummary.fromJson(j),
    originalTitle: j['originalTitle'] as String?,
    overview: j['overview'] as String?,
    voteCount: j['voteCount'] as int?,
    credits: (j['credits'] as List? ?? const []).map((c) => Credit.fromJson(c as Map<String, dynamic>)).toList(),
    externalIds: {for (final e in (j['externalIds'] as List? ?? const [])) e['provider'] as String: e['externalId'] as String},
    match: match,
  );
}

enum AvailabilityStatus { notConfigured, available, noOffers, unavailable }

enum OfferType {
  subscription('Abonelikle'),
  free('Ücretsiz'),
  ads('Reklamlı'),
  rent('Kirala'),
  buy('Satın al');

  const OfferType(this.label);
  final String label;
}

class StreamingOffer {
  const StreamingOffer(this.service, this.type);
  final String service;
  final OfferType type;
}

class Availability {
  const Availability(this.status, this.offers, {this.isSample = false});
  final AvailabilityStatus status;
  final List<StreamingOffer> offers;

  /// True while the data comes from the prototype's sample layer, not a real provider.
  final bool isSample;
}

enum Reaction { none, like, dislike }

/// Where an interaction happened (the API records it with the event). Onboarding has its own endpoint.
enum InteractionSource {
  home('Home'),
  swipe('Swipe'),
  detail('Detail'),
  search('Search'),
  library('Library'),
  tonight('Tonight'),
  trends('Trends');

  const InteractionSource(this.api);
  final String api;
}

class InteractionState {
  const InteractionState({this.isWatched = false, this.inWatchlist = false, this.reaction = Reaction.none, this.rating});

  final bool isWatched;
  final bool inWatchlist;
  final Reaction reaction;
  final int? rating;

  static const empty = InteractionState();

  bool get isEmpty => !isWatched && !inWatchlist && reaction == Reaction.none && rating == null;

  InteractionState copyWith({bool? isWatched, bool? inWatchlist, Reaction? reaction, int? Function()? rating}) => InteractionState(
    isWatched: isWatched ?? this.isWatched,
    inWatchlist: inWatchlist ?? this.inWatchlist,
    reaction: reaction ?? this.reaction,
    rating: rating == null ? this.rating : rating(),
  );
}

/// Mirrors the API's InteractionAction values.
enum InteractionAction { like, dislike, clearReaction, skip, watchlistAdd, watchlistRemove, watched, unwatched }

class Review {
  const Review({
    required this.id,
    required this.mediaId,
    required this.authorId,
    required this.authorName,
    required this.body,
    required this.containsSpoilers,
    this.spoilerSuspected = false,
    this.rating,
    required this.createdAt,
    this.isEdited = false,
    this.isMine = false,
    this.viewerReported = false,
    this.isHidden = false,
  });

  final String id;
  final String mediaId;
  final String authorId;
  final String authorName;
  final String body;
  final bool containsSpoilers;

  /// Not marked by the author, but it reads like a spoiler: hidden the same way until the author overrules it.
  final bool spoilerSuspected;
  final int? rating;
  final DateTime createdAt;
  final bool isEdited;
  final bool isMine;
  final bool viewerReported;

  /// A moderator removed it: only its author still sees it.
  final bool isHidden;

  Review copyWith({
    String? body,
    bool? containsSpoilers,
    bool? spoilerSuspected,
    int? Function()? rating,
    bool? isEdited,
    bool? viewerReported,
  }) => Review(
    id: id,
    mediaId: mediaId,
    authorId: authorId,
    authorName: authorName,
    body: body ?? this.body,
    containsSpoilers: containsSpoilers ?? this.containsSpoilers,
    spoilerSuspected: spoilerSuspected ?? this.spoilerSuspected,
    rating: rating == null ? this.rating : rating(),
    createdAt: createdAt,
    isEdited: isEdited ?? this.isEdited,
    isMine: isMine,
    viewerReported: viewerReported ?? this.viewerReported,
    isHidden: isHidden,
  );
}

class CommunitySummary {
  const CommunitySummary({required this.ratingCount, this.average, required this.distribution, required this.reviewCount, this.mine});
  final int ratingCount;

  /// The viewer's own review, whichever page of reviews it falls on.
  final Review? mine;
  final double? average;

  /// Count per rating 1..10 (index 0 = rating 1).
  final List<int> distribution;
  final int reviewCount;
}

/// "Listem" holds what will be watched, "Kütüphanem" what has been; a title is never in both.
enum LibraryView {
  watchlist(
    'Listem',
    'Listen henüz boş.',
    'Kaydır ekranında yukarı kaydırdığın ya da “Listeme ekle” dediğin her yapım burada seni bekler.',
  ),
  watched('Kütüphanem', 'Kütüphanen henüz boş.', 'Daha önce izlediklerini ekledikçe burası senin arşivin olur.'),

  /// Watched and loved: the hearts of the library.
  loved('Sevdiklerim', 'Henüz sevdiğin bir yapım işaretlemedin.', 'Kütüphanendeki bir yapımın kalbine dokun; burada birikir.'),

  /// Liked without having been watched ("Bana göre"): it teaches the taste, it is not a library entry.
  taste('Zevkini oluşturanlar', 'Henüz sağa kaydırdığın bir yapım yok.', 'Sağa kaydırdıkça zevkin burada şekillenir.');

  const LibraryView(this.label, this.emptyTitle, this.emptyBody);
  final String label;
  final String emptyTitle;
  final String emptyBody;
}

class LibraryItem {
  const LibraryItem(this.media, this.state, this.addedAt, this.matchPercent);
  final MediaSummary media;
  final InteractionState state;

  /// Null when the API has no date for the entry.
  final DateTime? addedAt;
  final int? matchPercent;
}

class LibraryCounts {
  const LibraryCounts({required this.watchlist, required this.watched, required this.liked, required this.loved});
  final int watchlist;
  final int watched;

  /// Every like, seen or not.
  final int liked;

  /// Watched and liked.
  final int loved;

  int of(LibraryView v) => switch (v) {
    LibraryView.watchlist => watchlist,
    LibraryView.watched => watched,
    LibraryView.loved => loved,
    LibraryView.taste => liked - loved,
  };
}

class ListSummary {
  const ListSummary({
    required this.id,
    required this.name,
    this.description,
    required this.itemCount,
    required this.previewPosters,
    required this.updatedAt,
    this.containsMedia,
    this.isPublic = false,
  });
  final String id;
  final String name;
  final String? description;

  /// Shared by link: anyone may read it on the web.
  final bool isPublic;
  final int itemCount;
  final List<String> previewPosters;
  final DateTime updatedAt;
  final bool? containsMedia;
}

class ListItem {
  const ListItem(this.media, this.addedAt, this.matchPercent);
  final MediaSummary media;
  final DateTime addedAt;
  final int? matchPercent;
}

class ListDetail {
  const ListDetail(this.summary, this.items);
  final ListSummary summary;

  /// One page of the list's titles.
  final PageOf<ListItem> items;
}

class LimitsLists {
  static const name = 80;
  static const description = 300;
}

enum TasteStage { starting, forming, strong }

class GenreShare {
  const GenreShare(this.name, this.share);
  final String name;
  final double share;
}

class Taste {
  const Taste({
    required this.stage,
    required this.positiveCount,
    required this.topGenres,
    required this.lessPreferred,
    this.movieShare,
    this.favoriteEra,
    this.ratedCount = 0,
    this.averageRating,
    required this.representative,
  });
  final TasteStage stage;
  final int positiveCount;
  final List<GenreShare> topGenres;
  final List<String> lessPreferred;
  final double? movieShare;
  final String? favoriteEra;
  final int ratedCount;
  final double? averageRating;
  final List<MediaSummary> representative;
}

class Profile {
  const Profile({required this.displayName, required this.email, required this.memberSince, required this.counts, required this.taste});
  final String displayName;
  final String email;
  final DateTime memberSince;
  final LibraryCounts counts;
  final Taste taste;
}

class UserCard {
  const UserCard({required this.id, required this.displayName, required this.followerCount, required this.isFollowing});
  final String id;
  final String displayName;
  final int followerCount;
  final bool isFollowing;
}

class PublicProfile {
  const PublicProfile({
    required this.id,
    required this.displayName,
    required this.followerCount,
    required this.followingCount,
    required this.isFollowing,
    required this.isSelf,
    this.isBlocked = false,
    this.taste,
  });
  final String id;
  final String displayName;
  final int followerCount;
  final int followingCount;
  final bool isFollowing;
  final bool isSelf;

  /// The viewer blocked this member: only the name is known, so the block can be undone.
  final bool isBlocked;
  final Taste? taste;
}

class BlockedUser {
  const BlockedUser(this.id, this.displayName);
  final String id;
  final String displayName;
}

class FollowingPage {
  const FollowingPage(this.users, this.followerCount, this.followingCount);

  /// One page of the members the viewer follows.
  final PageOf<UserCard> users;
  final int followerCount;
  final int followingCount;
}

class PersonSummary {
  const PersonSummary(this.id, this.name, this.knownFor);
  final String id;
  final String name;
  final List<String> knownFor;
}

class SearchResults {
  const SearchResults(this.media, this.people);
  final List<Recommended> media;
  final List<PersonSummary> people;
}

enum CatalogSort {
  popularity('Popüler'),
  rating('En yüksek puan'),
  newest('En yeni'),
  match('Bana en uygun');

  const CatalogSort(this.label);
  final String label;
}

class CatalogQuery {
  const CatalogQuery({
    this.type,
    this.genres = const {},
    this.yearFrom,
    this.minRating,
    this.maxRuntime,
    this.personId,
    this.personName,
    this.sort = CatalogSort.popularity,
    this.collection,
  });

  final MediaType? type;
  final Set<String> genres;
  final int? yearFrom;
  final double? minRating;
  final int? maxRuntime;
  final String? personId;
  final String? personName;
  final CatalogSort sort;

  /// A server-side Discover preset (GET /catalog?collection=…): top-rated, hidden-gems, new.
  final String? collection;

  int get activeFilterCount => genres.length + (yearFrom != null ? 1 : 0) + (minRating != null ? 1 : 0) + (maxRuntime != null ? 1 : 0);

  CatalogQuery copyWith({
    MediaType? Function()? type,
    Set<String>? genres,
    int? Function()? yearFrom,
    double? Function()? minRating,
    int? Function()? maxRuntime,
    String? Function()? personId,
    String? Function()? personName,
    CatalogSort? sort,
    String? Function()? collection,
  }) => CatalogQuery(
    type: type == null ? this.type : type(),
    genres: genres ?? this.genres,
    yearFrom: yearFrom == null ? this.yearFrom : yearFrom(),
    minRating: minRating == null ? this.minRating : minRating(),
    maxRuntime: maxRuntime == null ? this.maxRuntime : maxRuntime(),
    personId: personId == null ? this.personId : personId(),
    personName: personName == null ? this.personName : personName(),
    sort: sort ?? this.sort,
    collection: collection == null ? this.collection : collection(),
  );
}

/// A genre of the catalogue and how many titles carry it (GET /catalog/facets).
typedef GenreFacet = ({String genre, int count});

class CatalogPage {
  const CatalogPage(
    this.items,
    this.totalCount, {
    required this.facetsGenres,
    this.page = 1,
    this.hasMore = false,
    this.personalized = false,
  });
  final List<Recommended> items;
  final int totalCount;
  final List<String> facetsGenres;
  final int page;
  final bool hasMore;

  /// True only when the answer is ranked by the viewer's own match (the API's `personalized`).
  final bool personalized;
}

enum SwipeTypeFilter {
  all('Karışık'),
  movie('Film'),
  tv('Dizi');

  const SwipeTypeFilter(this.label);
  final String label;
}

/// Right, left and up; [watchlistAdded] has no direction, it is an action in the "…" menu.
enum SwipeDecision { liked, disliked, watched, watchlistAdded }

class SwipeBatch {
  const SwipeBatch(this.items, this.hasMore, this.signalCount, this.confidence);
  final List<Recommended> items;
  final bool hasMore;
  final int signalCount;
  final MatchConfidence confidence;
}

enum TrendWindow { day, week }

class TrendItem {
  const TrendItem(this.media, this.rank, this.matchPercent, this.inWatchlist);
  final MediaSummary media;
  final int rank;
  final int? matchPercent;
  final bool inWatchlist;
}

class TrendPage {
  const TrendPage(this.items, this.capturedAt);
  final List<TrendItem> items;

  /// Null until the provider list has been imported.
  final DateTime? capturedAt;
}

class SessionUser {
  const SessionUser({
    required this.id,
    required this.email,
    required this.displayName,
    this.memberSince,
    required this.onboardingCompleted,
  });
  final String id;
  final String email;
  final String displayName;

  /// Not part of the API's user answer (the profile carries it); known only for the sample member.
  final DateTime? memberSince;
  final bool onboardingCompleted;

  SessionUser copyWith({String? displayName, bool? onboardingCompleted}) => SessionUser(
    id: id,
    email: email,
    displayName: displayName ?? this.displayName,
    memberSince: memberSince,
    onboardingCompleted: onboardingCompleted ?? this.onboardingCompleted,
  );
}

enum OnboardingPreference { like, dislike }

/// A title's trailer on YouTube (GET /media/{id}/trailer, when its status is Available).
class Trailer {
  const Trailer(this.youTubeKey, {this.name, this.language});
  final String youTubeKey;
  final String? name;
  final String? language;

  /// YouTube ids only: nothing else may shape the URL the app opens.
  static final _id = RegExp(r'^[A-Za-z0-9_-]{6,20}$');
  static bool isValidKey(String? key) => key != null && _id.hasMatch(key);

  Uri get watchUri => Uri.https('www.youtube.com', '/watch', {'v': youTubeKey});
}

/// A cast or crew member (GET /people/{id}); their titles are the catalog filtered by person.
class PersonDetail {
  const PersonDetail({
    required this.id,
    required this.name,
    this.profileUrl,
    this.roles = const [],
    this.titleCount = 0,
    this.biography,
    this.biographyLanguage,
    this.birthday,
    this.deathday,
    this.placeOfBirth,
    this.profileComplete = true,
    this.isSample = false,
  });
  final String id;
  final String name;
  final String? profileUrl;
  final List<CreditRole> roles;
  final int titleCount;
  final String? biography;
  final String? biographyLanguage;
  final DateTime? birthday;
  final DateTime? deathday;
  final String? placeOfBirth;

  /// False when the biography source could not be reached.
  final bool profileComplete;
  final bool isSample;

  factory PersonDetail.fromJson(Map<String, dynamic> j) => PersonDetail(
    id: j['id'] as String,
    name: j['name'] as String,
    profileUrl: j['profileUrl'] as String?,
    roles: [for (final r in (j['roles'] as List? ?? const [])) CreditRole.parse(r as String)],
    titleCount: j['titleCount'] as int? ?? 0,
    biography: j['biography'] as String?,
    biographyLanguage: j['biographyLanguage'] as String?,
    birthday: DateTime.tryParse(j['birthday'] as String? ?? ''),
    deathday: DateTime.tryParse(j['deathday'] as String? ?? ''),
    placeOfBirth: j['placeOfBirth'] as String?,
    profileComplete: j['profileComplete'] as bool? ?? true,
  );
}

/// A review by a member the viewer follows (GET /feed). Nothing else about a member appears in the feed.
class FeedItem {
  const FeedItem({
    required this.reviewId,
    required this.authorId,
    required this.authorName,
    required this.mediaId,
    required this.mediaTitle,
    this.mediaYear,
    this.posterSmallUrl,
    required this.body,
    this.bodyTruncated = false,
    this.containsSpoilers = false,
    this.rating,
    required this.createdAt,
  });
  final String reviewId;
  final String authorId;
  final String authorName;
  final String mediaId;
  final String mediaTitle;
  final int? mediaYear;
  final String? posterSmallUrl;
  final String body;
  final bool bodyTruncated;
  final bool containsSpoilers;
  final int? rating;
  final DateTime createdAt;
}

enum NotificationKind { newFollower, followeeReview }

/// GET /notifications: a new follower, or a review by someone the viewer follows.
class AppNotification {
  const AppNotification({
    required this.kind,
    required this.actorId,
    required this.actorName,
    this.mediaId,
    this.mediaTitle,
    required this.occurredAt,
    this.isUnread = false,
  });
  final NotificationKind kind;
  final String actorId;
  final String actorName;
  final String? mediaId;
  final String? mediaTitle;
  final DateTime occurredAt;
  final bool isUnread;
}

class NotificationList {
  const NotificationList(this.items, this.unreadCount);
  final List<AppNotification> items;
  final int unreadCount;
}
