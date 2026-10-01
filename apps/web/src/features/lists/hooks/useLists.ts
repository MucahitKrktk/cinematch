import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useViewerKey } from '@/features/auth/model/useSession'
import { ApiError } from '@/shared/api/httpClient'
import {
  createList,
  deleteList,
  fetchListDetail,
  fetchListPage,
  fetchMembership,
  listKeys,
  updateList,
  type ListInput,
} from '../api/listsApi'

const notFound = (error: unknown) => error instanceof ApiError && error.status === 404

export function useLists() {
  const viewer = useViewerKey()
  return useInfiniteQuery({
    queryKey: listKeys.pages(viewer),
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => fetchListPage(pageParam, signal),
    getNextPageParam: (last) => (last.hasMore ? last.page + 1 : undefined),
    staleTime: 30_000,
  })
}

export function useListDetail(id: string) {
  const viewer = useViewerKey()
  return useInfiniteQuery({
    queryKey: listKeys.detail(viewer, id),
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => fetchListDetail(id, pageParam, signal),
    getNextPageParam: (last) => (last.hasMore ? last.page + 1 : undefined),
    // Missing or someone else's list: show "not found" at once instead of retrying.
    retry: (count, error) => !notFound(error) && count < 2,
    staleTime: 30_000,
  })
}

/** Every list with whether it holds `mediaId` (the picker); loads only while the picker is open. */
export function useMembership(mediaId: string, enabled: boolean) {
  const viewer = useViewerKey()
  return useQuery({
    queryKey: listKeys.membership(viewer, mediaId),
    queryFn: ({ signal }) => fetchMembership(mediaId, signal),
    enabled,
    staleTime: 0,
  })
}

/** Create / edit / delete; every list view of the viewer refreshes afterwards. */
export function useListMutations() {
  const viewer = useViewerKey()
  const queryClient = useQueryClient()
  const refresh = () => queryClient.invalidateQueries({ queryKey: listKeys.viewer(viewer) })

  return {
    create: useMutation({ mutationFn: (input: ListInput) => createList(input), onSuccess: refresh }),
    update: useMutation({ mutationFn: ({ id, input }: { id: string; input: ListInput }) => updateList(id, input), onSuccess: refresh }),
    remove: useMutation({
      mutationFn: (id: string) => deleteList(id).catch((error: unknown) => {
        if (!notFound(error)) throw error // already gone (another tab, a double tap): the goal is reached
        return null
      }),
      onSuccess: (_, id) => {
        queryClient.removeQueries({ queryKey: listKeys.detail(viewer, id) })
        return refresh()
      },
    }),
  }
}

export const isNotFound = notFound
