/**
 * Optimistic toggles keyed by id (a list in the picker, a title in a list, a member to follow): the new value shows at
 * once, a second tap while the request is in flight is ignored (no duplicate or crossed requests), a failure rolls back
 * to the server value.
 */
export interface OptimisticState {
  overrides: Record<string, boolean>
  pending: Record<string, true>
  /** Key whose last change failed (for the inline message). */
  failed: string | null
}

export type OptimisticAction =
  | { type: 'start'; key: string; next: boolean }
  | { type: 'settle'; key: string }
  | { type: 'fail'; key: string }
  | { type: 'dismiss' }

export const initialOptimistic: OptimisticState = { overrides: {}, pending: {}, failed: null }

const without = <T,>(record: Record<string, T>, key: string) => Object.fromEntries(Object.entries(record).filter(([k]) => k !== key)) as Record<string, T>

export function optimisticReducer(state: OptimisticState, action: OptimisticAction): OptimisticState {
  switch (action.type) {
    case 'start':
      if (state.pending[action.key]) return state
      return { overrides: { ...state.overrides, [action.key]: action.next }, pending: { ...state.pending, [action.key]: true }, failed: null }
    case 'settle':
      return { ...state, overrides: without(state.overrides, action.key), pending: without(state.pending, action.key) }
    case 'fail':
      return { overrides: without(state.overrides, action.key), pending: without(state.pending, action.key), failed: action.key }
    case 'dismiss':
      return { ...state, failed: null }
  }
}

export const shownValue = (state: OptimisticState, key: string, server: boolean) => state.overrides[key] ?? server
