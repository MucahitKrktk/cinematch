import { useQuery } from '@tanstack/react-query'
import { useViewerKey } from '@/features/auth/model/useSession'
import { fetchAvailability, fetchMediaDetail, fetchSimilar, mediaDetailKeys } from '../api/mediaDetailApi'

const FIVE_MINUTES = 5 * 60_000

export function useMediaDetail(id: string) {
  const viewer = useViewerKey()
  return useQuery({
    queryKey: mediaDetailKeys.detail(id, viewer),
    queryFn: ({ signal }) => fetchMediaDetail(id, signal),
    staleTime: FIVE_MINUTES,
  })
}

/** Below-the-fold data is only requested once its section approaches the viewport. */
export function useSimilar(id: string, enabled: boolean) {
  const viewer = useViewerKey()
  return useQuery({
    queryKey: mediaDetailKeys.similar(id, viewer),
    queryFn: ({ signal }) => fetchSimilar(id, signal),
    staleTime: FIVE_MINUTES,
    enabled,
  })
}

export function useAvailability(id: string, country: string, enabled: boolean) {
  return useQuery({
    queryKey: mediaDetailKeys.availability(id, country),
    queryFn: ({ signal }) => fetchAvailability(id, country, signal),
    staleTime: FIVE_MINUTES,
    enabled,
  })
}
