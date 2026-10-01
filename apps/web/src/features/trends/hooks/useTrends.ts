import { keepPreviousData, useInfiniteQuery, useQueryClient, type InfiniteData } from '@tanstack/react-query'
import { useCallback } from 'react'
import { useSession, useViewerKey } from '@/features/auth/model/useSession'
import { fetchTrendPage, trendKeys, type TrendPage } from '../api/trendsApi'
import { toApiQuery, type TrendChoices } from '../model/trends'

/** Trend lists are bounded by the import (≈60 per list); pages of 20 load on request ("Daha fazla göster"). */
export function useTrends(choices: TrendChoices) {
  const session = useSession()
  const viewer = useViewerKey()
  const queryClient = useQueryClient()
  const { window, type } = toApiQuery(choices)

  const query = useInfiniteQuery({
    queryKey: trendKeys.list({ window, type }, viewer),
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => fetchTrendPage({ window, type }, pageParam, signal),
    getNextPageParam: (last) => (last.hasMore ? last.page + 1 : undefined),
    placeholderData: keepPreviousData, // the previous list stays (dimmed) while another window/type loads
    staleTime: 5 * 60_000,
  })

  /** A confirmed watchlist change is written into every loaded page, so the card does not flicker back. */
  const setInWatchlist = useCallback(
    (mediaId: string, inWatchlist: boolean) =>
      queryClient.setQueryData<InfiniteData<TrendPage>>(trendKeys.list({ window, type }, viewer), (data) =>
        data && {
          ...data,
          pages: data.pages.map((page) => ({
            ...page,
            items: page.items.map((item) => (item.media.id === mediaId ? { ...item, inWatchlist } : item)),
          })),
        },
      ),
    [queryClient, viewer, window, type],
  )

  const first = query.data?.pages[0]
  return {
    query,
    signedIn: session.status === 'authenticated',
    items: query.data?.pages.flatMap((p) => p.items) ?? [],
    total: first?.totalCount ?? 0,
    source: first?.source ?? null,
    capturedAtUtc: first?.capturedAtUtc ?? null,
    setInWatchlist,
  }
}

export type TrendsResult = ReturnType<typeof useTrends>
