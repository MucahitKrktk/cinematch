import { keepPreviousData, useInfiniteQuery } from '@tanstack/react-query'
import { useViewerKey } from '@/features/auth/model/useSession'
import { fetchLibrary, libraryKeys } from '../api/libraryApi'
import { toLibraryApiQuery, type LibraryFilters, type LibraryView } from '../model/libraryParams'

const MAX_PAGES = 10

export function useLibrary(view: LibraryView, filters: LibraryFilters) {
  const viewer = useViewerKey()
  const apiQuery = toLibraryApiQuery(view, filters)
  const queryKey = libraryKeys.list(apiQuery, viewer)
  const query = useInfiniteQuery({
    queryKey,
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => fetchLibrary(apiQuery, pageParam, signal),
    getNextPageParam: (last, pages) => (last.hasMore && pages.length < MAX_PAGES ? last.page + 1 : undefined),
    placeholderData: keepPreviousData,
  })
  return { query, queryKey, items: query.data?.pages.flatMap((p) => p.items) ?? [], first: query.data?.pages[0] }
}
