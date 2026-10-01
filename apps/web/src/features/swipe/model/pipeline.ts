import type { InteractionAction } from '@/features/interactions/api/interactionsApi'
import type { SwipeCardData } from '../api/swipeApi'
import type { DeckAction, SwipeDecision } from './deck'

export const decisionAction: Record<SwipeDecision, InteractionAction> = {
  like: 'Like',
  dislike: 'Dislike',
  skip: 'Skip',
  watchlist: 'WatchlistAdd',
}

interface PipelineDeps {
  dispatch: (action: DeckAction) => void
  persist: (mediaId: string, action: InteractionAction) => Promise<unknown>
  onPersisted: () => void
}

/**
 * The one swipe action pipeline (buttons, keyboard, gestures, "+"): optimistic decide → card exits → the interaction
 * is persisted, or the card comes back first and progress rolls back. The lock (the card animating out) rejects a
 * second commit until the exit finishes, so a double click can never skip two cards.
 */
export function createDecisionPipeline({ dispatch, persist, onPersisted }: PipelineDeps) {
  let lock: string | null = null
  let complete = false
  return {
    /** The session reached its size: further commits are rejected until a new session starts. */
    setComplete(value: boolean) {
      complete = value
    },
    /** Returns false when rejected (another card is still animating out, or the session is complete). */
    decide(card: SwipeCardData, decision: SwipeDecision): boolean {
      if (lock || complete) return false
      const id = card.media.id
      lock = id
      dispatch({ type: 'decide', card, decision })
      persist(id, decisionAction[decision])
        .then(() => {
          dispatch({ type: 'persisted', id })
          onPersisted()
        })
        .catch(() => {
          if (lock === id) lock = null
          dispatch({ type: 'persistFailed', card, decision })
        })
      return true
    },
    exited(id: string) {
      if (lock === id) lock = null
      dispatch({ type: 'exited', id })
    },
    reset() {
      lock = null
    },
  }
}

export type DecisionPipeline = ReturnType<typeof createDecisionPipeline>
