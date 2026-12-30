import { describe, expect, it, vi } from 'vitest'
import type { SwipeCardData } from '../api/swipeApi'
import { BATCH_SIZE, buildDeck, deckReducer, excludeIds, initialDeckState, loadStoredSession, mergeRecent, PREFETCH_AT, summaryPicks } from './deck'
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
  })

  it('springs back below the threshold (cancelled drag)', () => {
    expect(resolveGesture({ dx: 90, dy: 0, vx: 0.2, vy: 0 })).toBeNull()
  })

  it('dragging or flicking up means "sonra izle"; down, or a short lift, springs back', () => {
    expect(resolveGesture({ dx: 0, dy: -130, vx: 0, vy: 0 })).toBe('watchlist')
    expect(resolveGesture({ dx: 0, dy: -40, vx: 0, vy: -0.8 })).toBe('watchlist')
    expect(resolveGesture({ dx: 50, dy: -300, vx: 1, vy: -2 })).toBe('watchlist') // mostly upward, even with a sideways flick
    expect(resolveGesture({ dx: 15, dy: -90, vx: 0, vy: 0 })).toBeNull()
    expect(resolveGesture({ dx: 0, dy: 200, vx: 0, vy: 1 })).toBeNull()
  })

  it('accepts fast flicks but not taps', () => {
    expect(resolveGesture({ dx: 40, dy: 0, vx: 0.9, vy: 0 })).toBe('like')
    expect(resolveGesture({ dx: 10, dy: 0, vx: 2, vy: 0 })).toBeNull()
  })

  it('reports intent strength and caps rotation', () => {
    expect(dragIntent({ dx: 60, dy: 0 })).toEqual({ decision: 'like', strength: 0.5 })
    expect(dragIntent({ dx: 0, dy: -60 })).toEqual({ decision: 'watchlist', strength: 0.5 })
    expect(dragIntent({ dx: 0, dy: 220 })).toEqual({ decision: null, strength: 0 })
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
    expect(deckReducer(state, { type: 'decide', card: card('b'), decision: 'watchlist' }).evaluated).toBe(2)
  })

  it('collects likes for the first summary, which suggests the closest matches and no exploration', () => {
    const state = deckReducer(deckReducer(fresh(), { type: 'decide', card: card('a'), decision: 'like' }), { type: 'exited', id: 'a' })
    expect(state.liked.map((l) => l.media.id)).toEqual(['a'])
    const items = [60, 90, 80, 70].map((matchPercent, i) => ({ ...card(String(i)), matchPercent }))
    items.push({ ...card('x'), matchPercent: 99, reason: { kind: 'Exploration', genres: [], similarTitle: null } })
    expect(summaryPicks(items).map((c) => c.matchPercent)).toEqual([90, 80, 70])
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
    expect(state.liked).toEqual([])
    expect(state.notice).toEqual({ title: 'Joker' })
  })

  it('brings a card back immediately when persistence fails mid-exit', () => {
    const cards = [card('a'), card('b')]
    let state = deckReducer(fresh(), { type: 'decide', card: card('a'), decision: 'dislike' })
    state = deckReducer(state, { type: 'persistFailed', card: card('a'), decision: 'dislike' })
    expect(state.exiting).toBeNull()
    expect(buildDeck(cards, state).map((c) => c.media.id)).toEqual(['a', 'b']) // no duplicate slot
  })

  it('keeps a heart only on the title just marked as watched', () => {
    let state = deckReducer(fresh(), { type: 'decide', card: card('a'), decision: 'watched' })
    state = deckReducer(state, { type: 'loved', id: 'a', value: true })
    expect(state.last?.loved).toBe(true)
    expect(state.liked).toEqual([]) // loved is about a seen film; "bana göre" is its own answer

    state = deckReducer(deckReducer(state, { type: 'exited', id: 'a' }), { type: 'decide', card: card('b'), decision: 'watchlist' })
    expect(deckReducer(state, { type: 'loved', id: 'b', value: true })).toBe(state)
    expect(deckReducer(state, { type: 'loved', id: 'a', value: true })).toBe(state)
  })

  it('has no session limit: decisions keep counting far past 20', () => {
    let state = fresh()
    for (let n = 0; n < 120; n++) {
      state = deckReducer(state, { type: 'decide', card: card(`c${n}`), decision: n % 3 === 0 ? 'like' : n % 3 === 1 ? 'dislike' : 'watchlist' })
      expect(state.exiting).not.toBeNull() // every one of them is accepted
      state = deckReducer(state, { type: 'exited', id: `c${n}` })
    }
    expect(state.evaluated).toBe(120)
    expect(Object.keys(state.decided)).toHaveLength(120)
  })

  it('a stored counter above the old limit is kept (it is only a counter)', () => {
    const store = new Map<string, string>([['cinematch.swipe.session', JSON.stringify({ sessionId: 's9', evaluated: 57 })]])
    vi.stubGlobal('sessionStorage', { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => void store.set(k, v) })
    try {
      expect(loadStoredSession()).toEqual({ sessionId: 's9', evaluated: 57 })
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('excludes what only the client knows — undecided cards and decisions being saved — first, within the API limit, however long the session', () => {
    let state = fresh()
    for (let n = 0; n < 150; n++) {
      state = deckReducer(state, { type: 'decide', card: card(`d${n}`), decision: 'like' })
      state = deckReducer(state, { type: 'exited', id: `d${n}` })
      if (n < 148) state = deckReducer(state, { type: 'persisted', id: `d${n}` }) // the last two are still being saved
    }
    const held = [card('h1'), card('h2'), card('h3')]

    const ids = excludeIds(held, state)

    expect(ids).toHaveLength(100)
    expect(ids.slice(0, 3)).toEqual(['h1', 'h2', 'h3']) // the deck's own cards can never be cut off by a long history
    expect(ids).toContain('d148')
    expect(ids).toContain('d149')
    expect(ids).toContain('d147') // then the newest saved decisions
    expect(new Set(ids).size).toBe(100)
  })

  it('says what the last decision did, and takes it back when saving failed', () => {
    const joker = card('a', 'Joker')
    expect(fresh().last).toBeNull()
    let state = deckReducer(fresh(), { type: 'decide', card: joker, decision: 'watched' })
    expect(state.last).toEqual({ id: 'a', title: 'Joker', decision: 'watched', loved: false })
    state = deckReducer(state, { type: 'persistFailed', card: joker, decision: 'watched' })
    expect(state.last).toBeNull()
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
  it('maps the arrows to the same directions as the gestures', () => {
    expect(['ArrowLeft', 'ArrowUp', 'ArrowRight'].map(keyToCommand)).toEqual(['dislike', 'watchlist', 'like'])
  })

  it('has no "+" shortcut and no other keys: +, =, Add, ArrowDown and unrelated keys do nothing', () => {
    expect(['+', '=', 'Add', 'ArrowDown', 'Escape', ' ', 's', 'Enter'].map(keyToCommand)).toEqual([null, null, null, null, null, null, null, null])
    expect(isEditableTarget(null)).toBe(false)
  })
})

describe('reasonText', () => {
  it('names the liked titles behind a similarity pick', () =>
    expect(reasonText({ kind: 'BecauseYouLiked', genres: ['Suç'], similarTitle: 'Ezel', likedTitles: ['Ezel', 'Çukur'] }, 'Medium')).toBe(
      'Bunları beğendiğin için: Ezel ve Çukur.',
    ))

  it('builds a Turkish taste sentence with a similar title', () =>
    expect(reasonText({ kind: 'TasteMatch', genres: ['Suç', 'Gerilim'], similarTitle: 'Se7en' }, 'Medium')).toBe(
      'Suç ve gerilim yapımlarını seviyorsun ve Se7en gibi yapımları beğendin.',
    ))

  it('adds a low-confidence note', () =>
    expect(reasonText({ kind: 'HighlyRated', genres: [], similarTitle: null }, 'Low')).toMatch(/netleşecek/))

  it('explains exploration picks', () =>
    expect(reasonText({ kind: 'Exploration', genres: ['İnceleme'], similarTitle: null }, 'High')).toBe(
      'Keşif önerisi: inceleme tarafında yeni bir şey dene.',
    ))

  it('adapts progress copy to confidence', () => expect(progressCopy('High').title).toBe('Seni iyi tanıyoruz'))
})

describe('decision pipeline', () => {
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

  it('maps every decision to its own signal: right → Like, left → Dislike, up → WatchlistAdd only, "Zaten izledim" → Watched (never a Skip)', () => {
    const t = setup(() => Promise.resolve())
    for (const [id, decision] of [['a', 'like'], ['b', 'dislike'], ['c', 'watchlist'], ['d', 'watched']] as const) {
      expect(t.pipeline.decide(card(id), decision)).toBe(true)
      t.pipeline.exited(id)
    }

    expect(t.calls).toEqual([['a', 'Like'], ['b', 'Dislike'], ['c', 'WatchlistAdd'], ['d', 'Watched']])
    expect(t.calls.map(([, action]) => action)).not.toContain('Skip')
    expect(t.state().recent.map((r) => r.kind)).toEqual(['watched', 'watchlist', 'dislike', 'like']) // "Son kaydırdıkların" keeps every kind
  })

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
    expect(t.state().notice).toEqual({ title: 'a' })
    expect(t.pipeline.decide(a, 'watchlist')).toBe(true) // the restored card can be added again
  })

  it('a fast double click (button or arrow key) commits one card only', () => {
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

  it('"Sevdin mi?" sends the heart after the watched it belongs to, and takes it back when that fails', async () => {
    let answer: (() => void) | undefined
    const t = setup(() => (t.calls.length === 1 ? new Promise<void>((resolve) => (answer = resolve)) : t.calls.length === 2 ? Promise.resolve() : Promise.reject(new Error('500'))))
    t.pipeline.decide(a, 'watched')
    t.pipeline.love('a', true)
    await settle()
    expect(t.calls).toEqual([['a', 'Watched']]) // still waiting for the first answer
    expect(t.state().last?.loved).toBe(true)

    answer?.()
    await settle()
    expect(t.calls).toEqual([['a', 'Watched'], ['a', 'Like']])

    t.pipeline.love('a', false)
    await settle()
    expect(t.calls.at(-1)).toEqual(['a', 'ClearReaction'])
    expect(t.state().last?.loved).toBe(true) // the server still has it
  })

  it('keeps accepting decisions long past the old 20-card limit', () => {
    const t = setup(() => Promise.resolve())
    for (let n = 0; n < 45; n++) {
      expect(t.pipeline.decide(card(`p${n}`), 'like')).toBe(true)
      t.pipeline.exited(`p${n}`)
    }
    expect(t.calls).toHaveLength(45)
    expect(t.state().evaluated).toBe(45)
  })
})


describe('endless feed (model level): batches on demand, no duplicates, honest end', () => {
  /** Stands in for GET /swipe: unjudged titles in popularity order, minus what the client excludes, `limit` at a time. */
  const catalog = Array.from({ length: 53 }, (_, i) => card(`m${i}`))
  function serve(judged: Set<string>, exclude: string[], limit: number) {
    const rest = catalog.filter((c) => !judged.has(c.media.id) && !exclude.includes(c.media.id))
    return { items: rest.slice(0, limit), hasMore: rest.length > limit }
  }

  it('lets a member go through the whole catalog in batches without ever seeing a card twice, then reports nothing left', () => {
    const judged = new Set<string>() // what the server has saved
    let state = fresh()
    let cards: SwipeCardData[] = []
    let hasMore = true
    let fetches = 0
    const shown: string[] = []
    const fetchNext = () => {
      const page = serve(judged, excludeIds(cards, state), BATCH_SIZE)
      cards = [...cards, ...page.items]
      hasMore = page.hasMore
      fetches++
    }

    fetchNext()
    for (let guard = 0; guard < 500; guard++) {
      let deck = buildDeck(cards, state)
      // prefetch before the stack runs dry (same rule as the hook)
      while (deck.length <= PREFETCH_AT && hasMore) {
        fetchNext()
        deck = buildDeck(cards, state)
      }
      const top = deck[0]
      if (!top) break
      shown.push(top.media.id)
      state = deckReducer(state, { type: 'decide', card: top, decision: guard % 2 === 0 ? 'like' : 'watchlist' })
      state = deckReducer(state, { type: 'exited', id: top.media.id })
      if (guard % 4 !== 3) {
        judged.add(top.media.id) // saved...
        state = deckReducer(state, { type: 'persisted', id: top.media.id })
      } // ...or, every fourth time, still in flight: only the client's exclusion keeps it from coming back
    }

    expect(shown.length).toBe(catalog.length) // every title was offered, far beyond 20
    expect(new Set(shown).size).toBe(shown.length) // none twice
    expect(state.evaluated).toBe(catalog.length)
    expect(buildDeck(cards, state)).toEqual([]) // nothing left
    expect(hasMore).toBe(false) // → the "no new films left" state, not an endless spinner
    expect(fetches).toBeGreaterThan(5) // it really paged
    expect(fetches).toBeLessThan(15) // and never loaded the catalog in one go
  })
})
