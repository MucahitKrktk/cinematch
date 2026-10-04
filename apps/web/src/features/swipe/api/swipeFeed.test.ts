import { InfiniteQueryObserver, QueryClient, type QueryObserverResult } from '@tanstack/react-query'
import { afterEach, describe, expect, it } from 'vitest'
import { cardsForType, matchesType, type SwipeType } from '../model/type'
import { excludeIds, initialDeckState } from '../model/deck'
import type { SwipeBatch, SwipeCardData } from './swipeApi'
import { swipeFeedOptions } from './swipeFeed'

const card = (id: string, type: 'Movie' | 'TvShow'): SwipeCardData => ({
  media: { id, type, title: id, year: 2020, runtimeMinutes: 100, posterUrl: null, posterSmallUrl: null, backdropUrl: null, backdropSmallUrl: null, tagline: null, genres: ['Dram'], rating: null },
  overview: null,
  matchPercent: 80,
  confidence: 'Low',
  reason: { kind: 'Popular', genres: [], similarTitle: null },
})
const batch = (...items: SwipeCardData[]): SwipeBatch => ({ items, hasMore: false, profile: { signalCount: 0, confidence: 'None' }, recent: [] })
const ids = (data: { pages: SwipeBatch[] } | undefined) => data?.pages.flatMap((p) => p.items.map((c) => c.media.id)) ?? []

describe('the screen never shows the wrong type', () => {
  const mixed = [card('film-1', 'Movie'), card('series-1', 'TvShow'), card('film-2', 'Movie'), card('series-2', 'TvShow')]

  it('Film drops series, Dizi drops films, Karışık keeps both — even when the server ignored the filter', () => {
    expect(cardsForType(mixed, 'movie').map((c) => c.media.id)).toEqual(['film-1', 'film-2'])
    expect(cardsForType(mixed, 'tv').map((c) => c.media.id)).toEqual(['series-1', 'series-2'])
    expect(cardsForType(mixed, 'all')).toEqual(mixed)
    expect(matchesType('movie', 'TvShow')).toBe(false)
    expect(matchesType('tv', 'Movie')).toBe(false)
    expect(matchesType('all', 'Movie') && matchesType('all', 'TvShow')).toBe(true)
  })

  it('cards that are filtered out of the deck stay excluded, so the next batch does not hand them back', () => {
    const state = initialDeckState({ sessionId: 's', evaluated: 0 })
    const excluded = excludeIds(mixed, state) // the hook passes everything it fetched, not just what it shows
    expect(excluded).toEqual(['film-1', 'series-1', 'film-2', 'series-2'])
    expect(excludeIds(cardsForType(mixed, 'movie'), state)).not.toContain('series-1') // (what would happen if only visible cards were excluded)
  })
})

describe('stale responses cannot reach another type’s deck', () => {
  const client = new QueryClient()
  afterEach(() => client.clear())

  /** One observer whose options change like the hook's do on every render; each type's request answers after its own delay. */
  function harness(delays: Record<SwipeType, number>) {
    const fetched: SwipeType[] = []
    const answer: Record<SwipeType, SwipeBatch> = {
      all: batch(card('mix-film', 'Movie'), card('mix-series', 'TvShow')),
      movie: batch(card('only-film', 'Movie')),
      tv: batch(card('only-series', 'TvShow')),
    }
    const options = (type: SwipeType) => ({
      ...swipeFeedOptions('viewer', 'session', 0, type),
      queryFn: async () => {
        fetched.push(type)
        await new Promise((r) => setTimeout(r, delays[type]))
        return answer[type]
      },
    })
    const observer = new InfiniteQueryObserver(client, options('all'))
    let selected: SwipeType = 'all'
    const onScreen: { selected: SwipeType; ids: string[] }[] = []
    const unsubscribe = observer.subscribe((result: QueryObserverResult<{ pages: SwipeBatch[] }>) => onScreen.push({ selected, ids: ids(result.data) }))
    return {
      fetched,
      onScreen,
      select(type: SwipeType) {
        selected = type
        observer.setOptions(options(type))
        onScreen.push({ selected, ids: ids(observer.getCurrentResult().data) }) // what the next render would draw
      },
      data: () => ids(observer.getCurrentResult().data),
      stop: unsubscribe,
    }
  }

  const settle = (ms: number) => new Promise((r) => setTimeout(r, ms))

  it('Karışık → Film → Dizi → Film in quick succession: the slow Karışık answer never lands in Film or Dizi', async () => {
    const h = harness({ all: 120, movie: 15, tv: 50 }) // Karışık answers last, Film first
    await settle(5)
    h.select('movie')
    await settle(5)
    h.select('tv')
    await settle(5)
    h.select('movie')
    await settle(250) // every response has arrived by now

    expect(h.data()).toEqual(['only-film']) // the final deck is Film's own answer
    for (const frame of h.onScreen) {
      if (frame.selected === 'movie') expect(frame.ids.every((id) => id === 'only-film'), `Film frame showed ${frame.ids}`).toBe(true)
      if (frame.selected === 'tv') expect(frame.ids.every((id) => id === 'only-series'), `Dizi frame showed ${frame.ids}`).toBe(true)
    }
    h.stop()
  })

  it('a switch shows an empty feed first (the deck is cleared), then the new type only', async () => {
    const h = harness({ all: 10, movie: 40, tv: 40 })
    await settle(60)
    expect(h.data()).toEqual(['mix-film', 'mix-series'])

    h.select('tv')
    expect(h.data()).toEqual([]) // nothing of the Karışık deck carries over while Dizi loads
    await settle(120)
    expect(h.data()).toEqual(['only-series'])
    h.stop()
  })

  it('switching back asks again instead of showing a deck that was left behind', async () => {
    const h = harness({ all: 10, movie: 10, tv: 10 })
    await settle(40)
    h.select('movie')
    await settle(40)
    h.select('tv')
    await settle(40)
    h.select('movie')
    await settle(40)

    expect(h.fetched.filter((t) => t === 'movie')).toHaveLength(2)
    expect(h.data()).toEqual(['only-film'])
    h.stop()
  })
})
