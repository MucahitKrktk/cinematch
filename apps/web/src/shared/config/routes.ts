/** Single source of truth for application paths. */
export const routes = {
  home: '/',
  discover: '/discover',
  swipe: '/swipe',
  tonight: '/tonight',
  trends: '/trends',
  lists: '/lists',
  following: '/following',
  watched: '/library/watched',
  watchlist: '/library/watchlist',
  favorites: '/library/favorites',
  search: '/search',
  profile: '/profile',
  notifications: '/notifications',
  login: '/login',
  register: '/register',
  forgotPassword: '/forgot-password',
  resetPassword: '/reset-password',
  settings: '/settings',
  privacy: '/privacy',
  terms: '/terms',
  onboarding: '/onboarding',
  movie: (id: string) => `/movie/${encodeURIComponent(id)}`,
  list: (id: string) => `/lists/${encodeURIComponent(id)}`,
  user: (id: string) => `/users/${encodeURIComponent(id)}`,
  /** Route pattern (not encoded). */
  userPattern: '/users/:userId',
  /** Route pattern (not encoded). */
  listPattern: '/lists/:listId',
  /** Route pattern (not encoded). */
  moviePattern: '/movie/:mediaId',
  /** Discover filtered to one person's titles (cast and crew cards link here; there is no person page). */
  personTitles: (personId: string) => `/discover?person=${encodeURIComponent(personId)}`,
  searchFor: (query: string) => `/search?q=${encodeURIComponent(query)}`,
  discoverBy: (params: { collection?: string; mood?: string }) =>
    `/discover?${new URLSearchParams(Object.entries(params).filter(([, v]) => v) as [string, string][])}`,
} as const
