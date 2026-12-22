import { useInfiniteQuery, useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useMemo, useReducer, useRef, useState } from 'react'
import { useViewerKey } from '@/features/auth/model/useSession'
import { homeQueryKeys } from '@/features/home/api/homeFeed'
import { applyInteraction } from '@/features/interactions/api/interactionsApi'
import { swipeFeedOptions } from '../api/swipeFeed'
import { fetchSwipeBatch, type SwipeCardData } from '../api/swipeApi'
import {
  BATCH_SIZE,
  buildDeck,
  deckReducer,
  excludeIds,
  initialDeckState,
  loadStoredSession,
  mergeRecent,
  PREFETCH_AT,
  saveStoredSession,
  SUMMARY_AT,
  type RecentEntry,
  type SwipeDecision,
} from '../model/deck'
import { createDecisionPipeline } from '../model/pipeline'
import { cardsForType, DEFAULT_SWIPE_TYPE, type SwipeType } from '../model/type'

const recentKind = { Liked: 'like', Disliked: 'dislike', Watched: 'watched', WatchlistAdded: 'watchlist' } as const

/**
 * Owns a swipe session: candidate batches, optimistic decisions, persistence and prefetching.
 * Buttons, keyboard, gestures and "Listeme ekle" all end up in `decide` — there is one action pipeline (`model/pipeline`).
 */
export function useSwipeSession() {
  const viewer = useViewerKey()
  const queryClient = useQueryClient()
  const [state, dispatch] = useReducer(deckReducer, undefined, () => initialDeckState(loadStoredSession()))
  /** A tab reopened past the tenth decision has already had its summary. */
  const [summarySeen, setSummarySeen] = useState(() => state.evaluated >= SUMMARY_AT)
  const [epoch, setEpoch] = useState(0)
  const [type, setType] = useState<SwipeType>(DEFAULT_SWIPE_TYPE)
  const watchlistInFlight = useRef(new Set<string>())
  /** Ids the next batch must skip: cards held but undecided and decisions still being saved (kept current by an effect). */
  const excludeRef = useRef<string[]>([])

  useEffect(() => saveStoredSession({ sessionId: state.sessionId, evaluated: state.evaluated }), [state.sessionId, state.evaluated])

  const query = useInfiniteQuery({
    ...swipeFeedOptions(viewer, state.sessionId, epoch, type),
    // `exclude` is read when the request is made, so every batch carries the latest list of what is held or decided.
    queryFn: ({ signal }) => fetchSwipeBatch(BATCH_SIZE, excludeRef.current, type, signal),
  })

  // Everything the server sent for this type's feed (used for exclusion and paging) vs. what may be shown: never the wrong type.
  const fetched = useMemo(() => query.data?.pages.flatMap((p) => p.items) ?? [], [query.data])
  const cards = useMemo(() => cardsForType(fetched, type), [fetched, type])
  const deck = useMemo(() => buildDeck(cards, state), [cards, state])

  useEffect(() => {
    excludeRef.current = excludeIds(fetched, state)
  }, [fetched, state])
  const lastPage = query.data?.pages.at(-1)
  const firstPage = query.data?.pages[0]

  const recent = useMemo(() => {
    const server: RecentEntry[] = (firstPage?.recent ?? []).map((r) => ({
      media: r.media,
      kind: recentKind[r.type],
    }))
    return mergeRecent(state.recent, server)
  }, [firstPage, state.recent])

  // Prefetch before the stack runs dry so there is no visible loading between cards.
  const { hasNextPage, isFetchingNextPage, isFetchNextPageError, fetchNextPage } = query
  useEffect(() => {
    if (deck.length <= PREFETCH_AT && hasNextPage && !isFetchingNextPage && !isFetchNextPageError) {
      void fetchNextPage()
    }
  }, [deck.length, hasNextPage, isFetchingNextPage, isFetchNextPageError, fetchNextPage])

  const invalidateHome = useCallback(
    () => void queryClient.invalidateQueries({ queryKey: homeQueryKeys.all }),
    [queryClient],
  )

  // One pipeline per session hook: it holds the exit lock across renders.
  const [pipeline] = useState(() =>
    createDecisionPipeline({
      dispatch,
      persist: (mediaId, action) => applyInteraction(mediaId, action, 'Swipe'),
      onPersisted: () => void queryClient.invalidateQueries({ queryKey: homeQueryKeys.all }),
    }),
  )

  /** Returns false when the decision is rejected (another card is still animating out). */
  const decide = useCallback((card: SwipeCardData, decision: SwipeDecision) => pipeline.decide(card, decision), [pipeline])
  const exited = useCallback((id: string) => pipeline.exited(id), [pipeline])

  const toggleWatchlist = useCallback(
    (card: SwipeCardData) => {
      const { media } = card
      if (watchlistInFlight.current.has(media.id)) return
      const value = !state.watchlist[media.id]
      watchlistInFlight.current.add(media.id)
      dispatch({ type: 'watchlist', media, value })

      applyInteraction(media.id, value ? 'WatchlistAdd' : 'WatchlistRemove', 'Swipe')
        .then(invalidateHome)
        .catch(() => dispatch({ type: 'watchlistFailed', media, value: !value }))
        .finally(() => watchlistInFlight.current.delete(media.id))
    },
    [state.watchlist, invalidateHome],
  )

  const refreshCandidates = useCallback(() => setEpoch((e) => e + 1), [])

  /**
   * Another type is another feed: the query key changes, so the deck is emptied and a fresh batch of that type is fetched (same
   * batching, preload and exclusion). Nothing judged is touched. A card that is mid-exit when the deck disappears would never
   * report "exited", so its lock is released here, or the next decision would be refused for good.
   */
  const changeType = useCallback(
    (next: SwipeType) => {
      if (next === type) return
      if (state.exiting) pipeline.exited(state.exiting.card.media.id)
      setType(next)
    },
    [type, state.exiting, pipeline],
  )
  // Only for someone still being learned: a member we already know well is not told "I started to know you".
  const summary = !summarySeen && state.evaluated >= SUMMARY_AT && !state.exiting && firstPage !== undefined && firstPage.profile.confidence !== 'High'
  const closeSummary = useCallback(() => setSummarySeen(true), [])
  const decidedIds = useMemo(() => Object.keys(state.decided), [state.decided])
  const dismissNotice = useCallback(() => dispatch({ type: 'dismissNotice' }), [])

  return {
    deck,
    summary,
    closeSummary,
    sessionId: state.sessionId,
    liked: state.liked,
    decidedIds,
    exiting: state.exiting,
    evaluated: state.evaluated,
    watchlist: state.watchlist,
    notice: state.notice,
    last: state.last,
    recent,
    confidence: lastPage?.profile.confidence ?? 'None',
    status: query.isPending ? 'loading' : query.isError && fetched.length === 0 ? 'error' : 'ready',
    exhausted: !query.isPending && deck.length === 0 && !hasNextPage && !isFetchingNextPage,
    fetchFailed: isFetchNextPageError && deck.length === 0,
    retry: () => void (fetched.length === 0 ? query.refetch() : fetchNextPage()),
    decide,
    exited,
    toggleWatchlist,
    refreshCandidates,
    type,
    changeType,
    dismissNotice,
  } as const
}
