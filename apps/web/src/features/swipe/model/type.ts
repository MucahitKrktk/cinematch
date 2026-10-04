/** What the Swipe feed offers: both films and series (the default), only films, or only series. */
export type SwipeType = 'all' | 'movie' | 'tv'

export const swipeTypeOptions: readonly { value: SwipeType; label: string }[] = [
  { value: 'all', label: 'Karışık' },
  { value: 'movie', label: 'Film' },
  { value: 'tv', label: 'Dizi' },
]

export const DEFAULT_SWIPE_TYPE: SwipeType = 'all'

/** Anything that has a media type (a card, a summary). */
interface Typed {
  media: { type: 'Movie' | 'TvShow' }
}

/** The one rule the screen lives by: Film shows only films, Dizi only series, Karışık both. */
export const matchesType = (type: SwipeType, mediaType: 'Movie' | 'TvShow') =>
  type === 'all' || (type === 'movie' ? mediaType === 'Movie' : mediaType === 'TvShow')

/**
 * What may be on screen. The server filters by type, but the screen never relies on that alone: a build that ignores `?type`
 * (an API that was not restarted after an upgrade, a stale proxy cache) would otherwise put series in the Film deck. Cards of the
 * wrong type are dropped here, before they can become a card; they stay in the exclusion list (see `excludeIds`) so the next batch
 * does not return them again.
 */
export function cardsForType<T extends Typed>(cards: readonly T[], type: SwipeType): T[] {
  return cards.filter((c) => matchesType(type, c.media.type))
}

/** The API's `type` parameter; the mix sends none, so the request is exactly what it always was. */
export const apiType = (type: SwipeType): 'Movie' | 'TvShow' | undefined => (type === 'movie' ? 'Movie' : type === 'tv' ? 'TvShow' : undefined)
