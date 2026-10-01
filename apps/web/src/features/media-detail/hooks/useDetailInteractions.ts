import { useQueryClient } from '@tanstack/react-query'
import { useCallback } from 'react'
import { useViewerKey } from '@/features/auth/model/useSession'
import type { InteractionState } from '@/features/interactions/api/interactionsApi'
import { useMediaInteractions } from '@/features/interactions/hooks/useMediaInteractions'
import { mediaDetailKeys, type MediaDetail } from '../api/mediaDetailApi'

/** Detail page actions via the shared interaction controller; confirmed state goes straight into the detail cache. */
export function useDetailInteractions(detail: MediaDetail) {
  const viewer = useViewerKey()
  const queryClient = useQueryClient()
  const onServerState = useCallback(
    (result: InteractionState) =>
      queryClient.setQueryData<MediaDetail>(mediaDetailKeys.detail(detail.id, viewer), (current) => (current ? { ...current, userState: result } : current)),
    [queryClient, detail.id, viewer],
  )
  return useMediaInteractions({ mediaId: detail.id, serverState: detail.userState, source: 'Detail', onServerState })
}

export type DetailInteractions = ReturnType<typeof useDetailInteractions>
