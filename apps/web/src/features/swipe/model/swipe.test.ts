import { describe, expect, it, vi } from 'vitest'
import type { SwipeCardData } from '../api/swipeApi'
import { buildDeck, deckReducer, excludeIds, initialDeckState, isSessionComplete, mergeRecent, SESSION_SIZE, type DeckState } from './deck'
import { dragIntent, dragRotation, resolveGesture } from './gesture'
import { isEditableTarget, keyToCommand } from './keyboard'
import { createDecisionPipeline } from './pipeline'
import { progressCopy, reasonText } from '@/entities/recommendation/reasonText'

const card = (id: string, title = id): SwipeCardData => ({
  media: { id, type: 'Movie', title, year: 2020, runtimeMinutes: 100, posterUrl: null, posterSmallUrl: null, backdropUrl: null, backdropSmallUrl: null, tagline: null, genres: ['Dram'], rating: null },
  overview: null,
  matchPercent: 80,
  confidence: 'Low',
  reason: { kind: 'Popular', genres: [], similarTitle: null },
})

const fresh = () => initialDeckState({ sessionId: 's1', evaluated: 0 })

describe('resolveGesture', () => {
  it('commits beyond the distance threshold', () => {
    expect(resolveGesture({ dx: 130, dy: 10, vx: 0, vy: 0 })).toBe('like')
    expect(resolveGesture({ dx: -125, dy: -20, vx: 0, vy: 0 })).toBe('dislike')
    expect(resolveGesture({ dx: 15, dy: -115, vx: 0, vy: 0 })).toBe('skip')
  })

  it('springs back below the threshold (cancelled drag) and on downward drags', () => {
    expect(resolveGesture({ dx: 90, dy: 0, vx: 0.2, vy: 0 })).toBeNull()
    expect(resolveGesture({ dx: 0, dy: 200, vx: 0, vy: 1 })).toBeNull()
  })

  it('accepts fast flicks but not taps', () => {
    expect(resolveGesture({ dx: 40, dy: 0, vx: 0.9, vy: 0 })).toBe('like')
    expect(resolveGesture({ dx: 10, dy: 0, vx: 2, vy: 0 })).toBeNull()
    expect(resolveGesture({ dx: 0, dy: -40, vx: 0, vy: -0.8 })).toBe('skip')
  })

  it('reports intent strength and caps rotation', () => {
    expect(dragIntent({ dx: 60, dy: 0 })).toEqual({ decision: 'like', strength: 0.5 })
    expect(dragIntent({ dx: 0, dy: -220 })).toEqual({ decision: 'skip', strength: 1 })
    expect(dragRotation(10_000)).toBe(8)
    expect(dragRotation(-60)).toBe(-2)
  })
})

describe('deckReducer', () => {
  it('locks while a card is exiting (double-action prevention)', () => {
    let state = deckReducer(fresh(), { type: 'decide', card: card('a'), decision: 'like' })
    const locked = deckReducer(state, { type: 'decide', card: card('b'), decision: 'like' })
    expect(locked).toBe(state)
    state = deckReducer(state, { type: 'exited', id: 'a' })
    expect(deckReducer(state, { type: 'decide', card: card('a'), decision: 'dislike' })).toBe(state) // same card twice
    expect(deckReducer(state, { type: 'decide', card: card('b'), decision: 'skip' }).evaluated).toBe(2)
  })

  it('restores a card to the front and rolls back progress when persistence fails', () => {
    const joker = card('a', 'Joker')
    const cards = [joker, card('b'), card('c')]
    let state = deckReducer(fresh(), { type: 'decide', card: joker, decision: 'like' })
    state = deckReducer(state, { type: 'exited', id: 'a' })
    expect(buildDeck(cards, state).map((c) => c.media.id)).toEqual(['b', 'c'])

    state = deckReducer(state, { type: 'persistFailed', card: joker, decision: 'like' })

    expect(buildDeck(cards, state).map((c) => c.media.id)).toEqual(['a', 'b', 'c'])
    expect(state.evaluated).toBe(0)
    expect(state.recent).toEqual([])
    expect(state.notice).toEqual({ kind: 'decision-failed', title: 'Joker' })
  })

  it('brings a card back immediately when persistence fails mid-exit', () => {
    const cards = [card('a'), card('b')]
    let state = deckReducer(fresh(), { type: 'decide', card: card('a'), decision: 'dislike' })
    state = deckReducer(state, { type: 'persistFailed', card: card('a'), decision: 'dislike' })
    expect(state.exiting).toBeNull()
    expect(buildDeck(cards, state).map((c) => c.media.id)).toEqual(['a', 'b']) // no duplicate slot
  })

  it('keeps watchlist independent from decisions and reverts it on failure', () => {
    const media = card('a').media
    let state = deckReducer(fresh(), { type: 'watchlist', media, value: true })
    expect(state.watchlist.a).toBe(true)
    expect(state.evaluated).toBe(0)
    state = deckReducer(state, { type: 'watchlistFailed', media, value: false })
    expect(state.watchlist.a).toBe(false)
    expect(state.recent).toEqual([])
  })

  it('completes the batch at the session size and starts a new session', () => {
    let state: DeckState = { ...fresh(), evaluated: SESSION_SIZE - 1 }
    state = deckReducer(state, { type: 'decide', card: card('z'), decision: 'skip' })
    expect(isSessionComplete(state)).toBe(false) // still animating
    state = deckReducer(state, { type: 'exited', id: 'z' })
    expect(isSessionComplete(state)).toBe(true)
    expect(deckReducer(state, { type: 'decide', card: card('y'), decision: 'like' })).toBe(state)

    state = deckReducer(state, { type: 'newSession', sessionId: 's2' })
    expect(state.evaluated).toBe(0)
    expect(excludeIds([card('y')], state)).toEqual(['z', 'y'])
  })

  it('merges local and server recents without duplicates', () => {
    const a = card('a').media
    const b = card('b').media
    expect(mergeRecent([{ media: a, kind: 'like' }], [{ media: a, kind: 'dislike' }, { media: b, kind: 'like' }])).toEqual([
      { media: a, kind: 'like' },
      { media: b, kind: 'like' },
    ])
  })
})

describe('keyboard', () => {
  it('maps arrows and plus', () => {
    expect(['ArrowLeft', 'ArrowRight', 'ArrowUp', '+', 'ArrowDown'].map(keyToCommand)).toEqual(['dislike', 'like', 'skip', 'watchlist', null])
    expect(isEditableTarget(null)).toBe(false)
  })
})

describe('reasonText', () => {
  it('builds a Turkish taste sentence with a similar title', () =>
    expect(reasonText({ kind: 'TasteMatch', genres: ['Suç', 'Gerilim'], similarTitle: 'Se7en' }, 'Medium')).toBe(
      'suç ve gerilim filmlerini seviyorsun ve Se7en gibi filmleri beğendin.',
    ))

  it('adds a low-confidence note', () =>
    expect(reasonText({ kind: 'HighlyRated', genres: [], similarTitle: null }, 'Low')).toMatch(/netleşecek/))

  it('explains exploration picks', () =>
    expect(reasonText({ kind: 'Exploration', genres: ['İnceleme'], similarTitle: null }, 'High')).toBe(
      'Keşif önerisi: inceleme tarafında yeni bir şey dene.',
    ))

  it('adapts progress copy to confidence', () => expect(progressCopy('High').title).toBe('Seni iyi tanıyoruz'))
})

describe('decision pipeline — "+" (add to watchlist and move on)', () => {
  const settle = () => new Promise((resolve) => setTimeout(resolve, 0))
  const [a, b] = [card('a'), card('b')]
  const deck3 = [a, b, card('c')]

  /** The real reducer behind the real pipeline; only the API call is faked. */
  function setup(persist: () => Promise<unknown>) {
    let state = fresh()
    const calls: [string, string][] = []
    const onPersisted = vi.fn()
    const pipeline = createDecisionPipeline({
      dispatch: (action) => {
        state = deckReducer(state, action)
      },
      persist: (id, action) => {
        calls.push([id, action])
        return persist()
      },
      onPersisted,
    })
    return { pipeline, calls, onPersisted, state: () => state }
  }

  it('saves WatchlistAdd, exits the card, shows the next one and counts progress', async () => {
    const t = setup(() => Promise.resolve())

    expect(t.pipeline.decide(a, 'watchlist')).toBe(true)
    expect(t.calls).toEqual([['a', 'WatchlistAdd']])
    expect(t.state().evaluated).toBe(1)
    expect(t.state().exiting?.card.media.id).toBe('a')
    expect(buildDeck(deck3, t.state()).map((c) => c.media.id)).toEqual(['b', 'c'])

    t.pipeline.exited('a')
    await settle()
    expect(t.state().exiting).toBeNull()
    expect(t.state().decided.a).toBe('saved')
    expect(t.onPersisted).toHaveBeenCalledOnce()
    expect(t.state().recent[0]).toMatchObject({ media: { id: 'a' }, kind: 'watchlist' })
    expect(buildDeck(deck3, t.state())[0]?.media.id).toBe('b')
    expect(excludeIds(deck3.slice(1), t.state())).toContain('a') // never offered again
  })

  it('brings the card back and rolls progress back when saving fails', async () => {
    const t = setup(() => Promise.reject(new Error('500')))

    t.pipeline.decide(a, 'watchlist')
    await settle()

    expect(t.state().evaluated).toBe(0)
    expect(t.state().exiting).toBeNull()
    expect(buildDeck(deck3, t.state())[0]?.media.id).toBe('a')
    expect(t.state().recent).toEqual([])
    expect(t.state().notice).toEqual({ kind: 'decision-failed', title: 'a' })
    expect(t.pipeline.decide(a, 'watchlist')).toBe(true) // the restored card can be added again
  })

  it('a fast double click (button or "+" key) commits one card only', () => {
    const t = setup(() => new Promise(() => undefined))

    expect(t.pipeline.decide(a, 'watchlist')).toBe(true)
    expect(t.pipeline.decide(a, 'watchlist')).toBe(false) // same card, before re-render
    expect(t.pipeline.decide(b, 'watchlist')).toBe(false) // next card while the first still exits
    expect(t.calls).toHaveLength(1)
    expect(t.state().evaluated).toBe(1)

    t.pipeline.exited('a')
    expect(t.pipeline.decide(b, 'like')).toBe(true)
    expect(t.calls.map(([id, action]) => `${id}:${action}`)).toEqual(['a:WatchlistAdd', 'b:Like'])
  })

  it('stops at the end of the session', () => {
    const t = setup(() => Promise.resolve())
    t.pipeline.setComplete(true)
    expect(t.pipeline.decide(a, 'watchlist')).toBe(false)
    expect(t.calls).toEqual([])
  })

  it('"+" on the keyboard maps to the same command as the button', () => {
    expect(['+', '=', 'Add'].map(keyToCommand)).toEqual(['watchlist', 'watchlist', 'watchlist'])
  })
})

