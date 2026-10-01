import type { InteractionAction, InteractionState } from '@/features/interactions/api/interactionsApi'

export type UserState = Pick<InteractionState, 'isWatched' | 'inWatchlist' | 'isFavorite' | 'reaction'>

export type DetailControl = 'watched' | 'watchlist' | 'favorite' | 'like' | 'dislike'

export interface PendingPatch {
  id: number
  control: DetailControl
  patch: Partial<UserState>
}

/** Server state with not-yet-confirmed optimistic patches applied in click order. */
export function applyPatches<T extends UserState>(base: T, patches: readonly PendingPatch[]): T {
  return patches.reduce<T>((state, { patch }) => ({ ...state, ...patch }), base)
}

/** Which API action a control triggers from the current state (every control is a toggle). */
export function actionFor(control: DetailControl, state: UserState): InteractionAction {
  switch (control) {
    case 'watched':
      return state.isWatched ? 'Unwatched' : 'Watched'
    case 'watchlist':
      return state.inWatchlist ? 'WatchlistRemove' : 'WatchlistAdd'
    case 'favorite':
      return state.isFavorite ? 'Unfavorite' : 'Favorite'
    case 'like':
      return state.reaction === 'Like' ? 'ClearReaction' : 'Like'
    case 'dislike':
      return state.reaction === 'Dislike' ? 'ClearReaction' : 'Dislike'
  }
}

/**
 * The field an action changes directly, applied optimistically. Derived effects (e.g. "watched removes
 * from watchlist", "favorite implies like") are left to the server's response, so domain rules are not duplicated.
 */
export function optimisticPatch(action: InteractionAction): Partial<UserState> {
  switch (action) {
    case 'Watched':
      return { isWatched: true }
    case 'Unwatched':
      return { isWatched: false }
    case 'WatchlistAdd':
      return { inWatchlist: true }
    case 'WatchlistRemove':
      return { inWatchlist: false }
    case 'Favorite':
      return { isFavorite: true }
    case 'Unfavorite':
      return { isFavorite: false }
    case 'Like':
      return { reaction: 'Like' }
    case 'Dislike':
      return { reaction: 'Dislike' }
    case 'ClearReaction':
      return { reaction: 'None' }
    default:
      return {}
  }
}
