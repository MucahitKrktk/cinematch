import { useQueryClient, type QueryClient } from '@tanstack/react-query'
import { useCallback, useMemo, useRef, useState } from 'react'
import { promptSignIn, signInReasons } from '@/features/auth/model/signInPrompt'
import { applyInteraction, type InteractionSource, type InteractionState } from '../api/interactionsApi'
import { actionFor, applyPatches, optimisticPatch, type DetailControl, type PendingPatch, type UserState } from '../model/interactionState'

/** Everything that shows interaction state; refreshed after any change so Home, Detail and Library converge. */
export function invalidateAfterInteraction(queryClient: QueryClient, mediaId: string) {
  void queryClient.invalidateQueries({ queryKey: ['home'] })
  void queryClient.invalidateQueries({ queryKey: ['media', mediaId] })
  void queryClient.invalidateQueries({ queryKey: ['profile'] })
  // Trend pages carry the watchlist bit too; they refetch when next shown (the active page is patched by its control).
  void queryClient.invalidateQueries({ queryKey: ['trends'], refetchType: 'none' })
  // Library lists refetch when next shown, so a just-removed row can still offer "undo".
  void queryClient.invalidateQueries({ queryKey: ['library'], refetchType: 'none' })
}

interface Options {
  mediaId: string
  /** Current server state; null for guests (actions open the sign-in prompt). */
  serverState: UserState | null
  source: InteractionSource
  /** Write the confirmed state into the caller's own cache (avoids flicker until refetch). */
  onServerState?: (state: InteractionState) => void
}

/**
 * Shared interaction controller (Detail, Library rows, Home "+"): optimistic patch of the touched field, a serial
 * queue so quick clicks are never dropped or raced, the server's full state (domain effects included) replaces it,
 * and a failure drops all patches. No domain rule is re-implemented here.
 */
export function useMediaInteractions({ mediaId, serverState, source, onServerState }: Options) {
  const queryClient = useQueryClient()
  const [patches, setPatches] = useState<PendingPatch[]>([])
  const [failed, setFailed] = useState(false)
  const queue = useRef<Promise<unknown>>(Promise.resolve())
  const sequence = useRef(0)

  const state = useMemo(() => (serverState ? applyPatches(serverState, patches) : null), [serverState, patches])

  const act = useCallback(
    (control: DetailControl) => {
      if (!state) {
        // A guest: say what the account is for, on the page they are on.
        promptSignIn(control === 'watchlist' ? signInReasons.watchlist : control === 'watched' ? signInReasons.watched : signInReasons.taste)
        return
      }
      const action = actionFor(control, state)
      const id = ++sequence.current
      setFailed(false)
      setPatches((current) => [...current, { id, control, patch: optimisticPatch(action) }])

      queue.current = queue.current
        .then(() => applyInteraction(mediaId, action, source))
        .then((result) => {
          onServerState?.(result)
          setPatches((current) => current.filter((p) => p.id !== id))
          invalidateAfterInteraction(queryClient, mediaId)
        })
        .catch(() => {
          setPatches([])
          setFailed(true)
          void queryClient.invalidateQueries({ queryKey: ['media', mediaId] })
        })
    },
    [state, mediaId, source, onServerState, queryClient],
  )

  return { state, pending: patches.map((p) => p.control), failed, act, dismissFailure: () => setFailed(false) }
}

export type MediaInteractions = ReturnType<typeof useMediaInteractions>
