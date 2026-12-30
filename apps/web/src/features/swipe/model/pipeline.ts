import type { InteractionAction } from '@/features/interactions/api/interactionsApi'
import type { SwipeCardData } from '../api/swipeApi'
import type { DeckAction, SwipeDecision } from './deck'

export const decisionAction: Record<SwipeDecision, InteractionAction> = {
  like: 'Like',
  dislike: 'Dislike',
  watched: 'Watched',
  watchlist: 'WatchlistAdd',
}

interface PipelineDeps {
  dispatch: (action: DeckAction) => void
  persist: (mediaId: string, action: InteractionAction) => Promise<unknown>
  onPersisted: () => void
}

/**
 * The one swipe action pipeline (buttons, keyboard, gestures, "Zaten izledim"): optimistic decide → card exits → the interaction
 * is persisted, or the card comes back first and progress rolls back. The lock (the card animating out) rejects a
 * second commit until the exit finishes, so a double click can never skip two cards.
 */
export function createDecisionPipeline({ dispatch, persist, onPersisted }: PipelineDeps) {
  let lock: string | null = null
  /** The latest decision on its way to the server: a heart must arrive after the "watched" it belongs to. */
  let saving: Promise<boolean> = Promise.resolve(true)
  return {
    /** Returns false when rejected (another card is still animating out). There is no session limit. */
    decide(card: SwipeCardData, decision: SwipeDecision): boolean {
      if (lock) return false
      const id = card.media.id
      lock = id
      dispatch({ type: 'decide', card, decision })
      saving = persist(id, decisionAction[decision])
        .then(() => {
          dispatch({ type: 'persisted', id })
          onPersisted()
          return true
        })
        .catch(() => {
          if (lock === id) lock = null
          dispatch({ type: 'persistFailed', card, decision })
          return false
        })
      return true
    },
    /** "Sevdin mi?" on the title just marked as watched. */
    love(id: string, value: boolean) {
      dispatch({ type: 'loved', id, value })
      saving = saving.then(async (saved) => {
        if (!saved) return false
        try {
          await persist(id, value ? 'Like' : 'ClearReaction')
          onPersisted()
        } catch {
          dispatch({ type: 'loved', id, value: !value })
        }
        return true
      })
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
