import { keepPreviousData, useInfiniteQuery } from '@tanstack/react-query'
import { useSession, useViewerKey } from '@/features/auth/model/useSession'
import { catalogKeys, fetchCatalogPage } from '../api/catalogApi'
import { toApiQuery, type CatalogFilters } from '../model/filters'

/** Controlled infinite loading: at most this many pages stay in the DOM. */
export const MAX_PAGES = 10

export function useCatalogResults(filters: CatalogFilters) {
  const session = useSession()
  const viewer = useViewerKey()
  const signedIn = session.status === 'authenticated'
  const apiQuery = toApiQuery(filters, signedIn)

  const query = useInfiniteQuery({
    queryKey: catalogKeys.page(apiQuery, viewer),
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => fetchCatalogPage(apiQuery, pageParam, signal),
    getNextPageParam: (last, pages) => (last.hasMore && pages.length < MAX_PAGES ? last.page + 1 : undefined),
    placeholderData: keepPreviousData, // keep showing results (dimmed) while a new filter loads
    staleTime: 60_000,
  })

  const first = query.data?.pages[0]
  return {
    query,
    signedIn,
    items: query.data?.pages.flatMap((p) => p.items) ?? [],
    total: first?.totalCount ?? 0,
    person: first?.person ?? null,
    personalized: first?.personalized ?? false,
    appliedSort: first?.sort,
    capped: (query.data?.pages.length ?? 0) >= MAX_PAGES && Boolean(query.data?.pages.at(-1)?.hasMore),
  }
}
