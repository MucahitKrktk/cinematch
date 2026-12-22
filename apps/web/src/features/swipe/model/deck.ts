import type { MediaSummary } from '@/entities/media/model'
import type { SwipeCardData } from '../api/swipeApi'
import type { Decision } from './gesture'

/** A committed card: one of the three directions, or "Listeme ekle" (add to watchlist and move on; never counts as a like). */
export type SwipeDecision = Decision | 'watchlist'

export const BATCH_SIZE = 10
export const PREFETCH_AT = 3
/** The first summary ("Seni tanımaya başladım") comes after this many decisions. */
export const SUMMARY_AT = 10
const MAX_EXCLUDE = 100
const MAX_RECENT = 3

export type RecentKind = SwipeDecision
export interface RecentEntry {
  media: MediaSummary
  kind: RecentKind
}

export interface LikedEntry {
  media: MediaSummary
  matchPercent: number
}

export type Notice = { kind: 'decision-failed' | 'watchlist-failed'; title: string }

export interface DeckState {
  sessionId: string
  /** Optimistic count of decisions made in this tab (pending + saved). Only a counter: nothing stops at any number. */
  evaluated: number
  /** Cards already decided; removed from the deck. */
  decided: Record<string, 'pending' | 'saved'>
  /** Cards whose decision failed to persist; shown again first. */
  restored: string[]
  /** Card animating out; also the double-action lock. */
  exiting: { card: SwipeCardData; decision: SwipeDecision } | null
  recent: RecentEntry[]
  /** Liked in this tab, newest first: shown in the first summary. */
  liked: LikedEntry[]
  watchlist: Record<string, boolean>
  notice: Notice | null
  /** The latest decision, kept on screen in words until the next one. */
  last: { title: string; decision: SwipeDecision } | null
}

export type DeckAction =
  | { type: 'decide'; card: SwipeCardData; decision: SwipeDecision }
  | { type: 'exited'; id: string }
  | { type: 'persisted'; id: string }
  | { type: 'persistFailed'; card: SwipeCardData; decision: SwipeDecision }
  | { type: 'watchlist'; media: MediaSummary; value: boolean }
  | { type: 'watchlistFailed'; media: MediaSummary; value: boolean }
  | { type: 'dismissNotice' }

export function initialDeckState(session: { sessionId: string; evaluated: number }): DeckState {
  return { ...session, decided: {}, restored: [], exiting: null, recent: [], liked: [], watchlist: {}, notice: null, last: null }
}

const withoutRecent = (recent: RecentEntry[], id: string, kind?: RecentKind) =>
  recent.filter((r) => r.media.id !== id || (kind !== undefined && r.kind !== kind))

export function deckReducer(state: DeckState, action: DeckAction): DeckState {
  switch (action.type) {
    case 'decide': {
      const id = action.card.media.id
      if (state.exiting || state.decided[id]) return state // locked / duplicate
      const recent: RecentEntry[] = [{ media: action.card.media, kind: action.decision }, ...withoutRecent(state.recent, id, 'watchlist')].slice(0, MAX_RECENT * 2)
      return {
        ...state,
        evaluated: state.evaluated + 1,
        decided: { ...state.decided, [id]: 'pending' },
        restored: state.restored.filter((r) => r !== id),
        exiting: { card: action.card, decision: action.decision },
        recent,
        liked: action.decision === 'like' ? [{ media: action.card.media, matchPercent: action.card.matchPercent }, ...state.liked] : state.liked,
        notice: null,
        last: { title: action.card.media.title, decision: action.decision },
      }
    }
    case 'exited':
      return state.exiting?.card.media.id === action.id ? { ...state, exiting: null } : state
    case 'persisted':
      return state.decided[action.id] === 'pending' ? { ...state, decided: { ...state.decided, [action.id]: 'saved' } } : state
    case 'persistFailed': {
      const id = action.card.media.id
      if (state.decided[id] !== 'pending') return state
      const decided = Object.fromEntries(Object.entries(state.decided).filter(([key]) => key !== id))
      return {
        ...state,
        evaluated: Math.max(0, state.evaluated - 1),
        decided,
        // Failed before its exit finished: bring the same card straight back instead of finishing the exit.
        exiting: state.exiting?.card.media.id === id ? null : state.exiting,
        restored: [id, ...state.restored],
        recent: withoutRecent(state.recent, id, action.decision),
        liked: state.liked.filter((l) => l.media.id !== id),
        notice: { kind: 'decision-failed', title: action.card.media.title },
        last: null,
      }
    }
    case 'watchlist':
    case 'watchlistFailed': {
      const { media, value } = action
      const recent = value
        ? [{ media, kind: 'watchlist' as const }, ...withoutRecent(state.recent, media.id, 'watchlist')]
        : withoutRecent(state.recent, media.id, 'watchlist')
      return {
        ...state,
        watchlist: { ...state.watchlist, [media.id]: value },
        recent,
        notice: action.type === 'watchlistFailed' ? { kind: 'watchlist-failed', title: media.title } : state.notice,
      }
    }
    case 'dismissNotice':
      return { ...state, notice: null }
  }
}

/** The three closest matches of a batch; exploration cards are deliberately off-taste and stay out. */
export function summaryPicks(items: readonly SwipeCardData[]): SwipeCardData[] {
  return items.filter((i) => i.reason.kind !== 'Exploration').sort((a, b) => b.matchPercent - a.matchPercent).slice(0, 3)
}

/** Visible deck: restored (failed) cards first, then fetched cards not yet decided. */
export function buildDeck(cards: readonly SwipeCardData[], state: DeckState): SwipeCardData[] {
  const byId = new Map(cards.map((c) => [c.media.id, c]))
  const exitingId = state.exiting?.card.media.id
  const restored = state.restored.flatMap((id) => (id === exitingId ? [] : (byId.get(id) ?? [])))
  const rest = cards.filter(
    (c) => !state.decided[c.media.id] && !state.restored.includes(c.media.id) && c.media.id !== exitingId,
  )
  const seen = new Set<string>()
  return [...restored, ...rest].filter((c) => !seen.has(c.media.id) && Boolean(seen.add(c.media.id)))
}

/**
 * Ids the server should not return again. The server already leaves out everything the member has judged (saved), so what
 * must be sent is what only this client knows about: cards fetched but not decided yet, and decisions still being saved.
 * Those come first, then the newest saved decisions as a safety margin, all capped at the API's limit — so however long
 * the session runs, the cards in the deck are never offered a second time.
 */
export function excludeIds(cards: readonly SwipeCardData[], state: DeckState): string[] {
  const held = cards.map((c) => c.media.id).filter((id) => state.decided[id] !== 'saved')
  const pending = Object.keys(state.decided).filter((id) => state.decided[id] === 'pending')
  const saved = Object.keys(state.decided).filter((id) => state.decided[id] === 'saved').reverse()
  return [...new Set([...held, ...pending, ...saved])].slice(0, MAX_EXCLUDE)
}

/** Local session decisions first, then server history; one entry per title. */
export function mergeRecent(local: readonly RecentEntry[], server: readonly RecentEntry[]): RecentEntry[] {
  const seen = new Set<string>()
  return [...local, ...server].filter((r) => !seen.has(r.media.id) && Boolean(seen.add(r.media.id))).slice(0, MAX_RECENT)
}

/* ---------- Session persistence (per tab) ---------- */

const STORAGE_KEY = 'cinematch.swipe.session'

export function loadStoredSession(): { sessionId: string; evaluated: number } {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY)
    if (raw) {
      const parsed = JSON.parse(raw) as { sessionId?: unknown; evaluated?: unknown }
      if (typeof parsed.sessionId === 'string' && typeof parsed.evaluated === 'number') {
        return { sessionId: parsed.sessionId, evaluated: Math.max(0, Math.floor(parsed.evaluated)) }
      }
    }
  } catch {
    // storage unavailable: start fresh
  }
  return { sessionId: crypto.randomUUID(), evaluated: 0 }
}

export function saveStoredSession(session: { sessionId: string; evaluated: number }) {
  try {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session))
  } catch {
    // non-critical
  }
}
