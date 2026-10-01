import { keepPreviousData, useInfiniteQuery, useQuery } from '@tanstack/react-query'
import { useViewerKey } from '@/features/auth/model/useSession'
import { ApiError } from '@/shared/api/httpClient'
import { fetchFollowing, fetchPublicProfile, MIN_QUERY, searchUsers, socialKeys } from '../api/socialApi'

export const isNotFound = (error: unknown) => error instanceof ApiError && error.status === 404

export function useFollowing() {
  const viewer = useViewerKey()
  return useInfiniteQuery({
    queryKey: socialKeys.following(viewer),
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => fetchFollowing(pageParam, signal),
    getNextPageParam: (last) => (last.hasMore ? last.page + 1 : undefined),
    staleTime: 30_000,
  })
}

/** Name search; runs from MIN_QUERY characters, keeps the previous results while the next query loads. */
export function useUserSearch(q: string) {
  const viewer = useViewerKey()
  const query = q.trim()
  return useInfiniteQuery({
    queryKey: socialKeys.search(viewer, query),
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => searchUsers(query, pageParam, signal),
    getNextPageParam: (last) => (last.hasMore ? last.page + 1 : undefined),
    enabled: query.length >= MIN_QUERY,
    placeholderData: keepPreviousData,
    staleTime: 30_000,
  })
}

export function usePublicProfile(id: string) {
  const viewer = useViewerKey()
  return useQuery({
    queryKey: socialKeys.profile(viewer, id),
    queryFn: ({ signal }) => fetchPublicProfile(id, signal),
    retry: (count, error) => !isNotFound(error) && count < 2,
    staleTime: 30_000,
  })
}
