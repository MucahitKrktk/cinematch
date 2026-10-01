import { useQuery } from '@tanstack/react-query'
import { useViewerKey } from '@/features/auth/model/useSession'
import { fetchHomeFeed, homeQueryKeys } from './homeFeed'

export function useHomeFeed() {
  const viewer = useViewerKey()
  return useQuery({
    queryKey: homeQueryKeys.feed(viewer),
    queryFn: ({ signal }) => fetchHomeFeed(signal),
  })
}
