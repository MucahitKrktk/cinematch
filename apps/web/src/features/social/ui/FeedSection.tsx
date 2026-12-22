import { useInfiniteQuery } from '@tanstack/react-query'
import { EyeOff, Star } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { initials } from '@/features/auth/model/initials'
import { useViewerKey } from '@/features/auth/model/useSession'
import { routes } from '@/shared/config/routes'
import { timeAgo } from '@/shared/lib/relativeTime'
import { Artwork } from '@/shared/ui/Artwork'
import { Button } from '@/shared/ui/Button'
import { Skeleton } from '@/shared/ui/Skeleton'
import { activityKeys, fetchFeed, type FeedItem } from '../api/activityApi'

/**
 * "Son paylaşımlar": reviews by the members you follow, newest first. Reviews are already public on each title's page;
 * nothing else about a member (what they watched, liked or saved) appears here. Hidden while there is nothing to show.
 */
export function FeedSection() {
  const viewer = useViewerKey()
  const query = useInfiniteQuery({
    queryKey: activityKeys.feed(viewer),
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => fetchFeed(pageParam, signal),
    getNextPageParam: (last) => (last.hasMore ? last.page + 1 : undefined),
    staleTime: 60_000,
  })
  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  // A failed or empty feed is not worth a panel of its own: the page's purpose (people) stays in front.
  if (query.isError || (!query.isPending && items.length === 0)) return null

  return (
    <section aria-labelledby="feed" className="mt-10">
      <h2 id="feed" className="text-section font-semibold text-fg">Son paylaşımlar</h2>
      <p className="mt-1 text-[13.5px] text-fg-muted">Takip ettiklerinin yazdığı yorumlar.</p>
      {query.isPending ? (
        <div className="mt-4 grid gap-2.5 xl:grid-cols-2 xl:gap-x-3.5" aria-busy="true" aria-label="Yükleniyor">
          <Skeleton className="h-36" />
          <Skeleton className="h-36" />
        </div>
      ) : (
        <>
          <ul className="mt-4 grid gap-2.5 xl:grid-cols-2 xl:gap-x-3.5">
            {items.map((item) => <FeedRow key={item.reviewId} item={item} />)}
          </ul>
          {query.hasNextPage && (
            <div className="mt-6 flex justify-center">
              <Button variant="secondary" className="border-line-strong bg-surface text-fg" disabled={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
                {query.isFetchingNextPage ? 'Yükleniyor…' : 'Daha fazla göster'}
              </Button>
            </div>
          )}
        </>
      )}
    </section>
  )
}

function FeedRow({ item }: { item: FeedItem }) {
  const [revealed, setRevealed] = useState(!item.containsSpoilers)
  const mediaTo = routes.media(item.media)

  return (
    <li className="flex gap-4 rounded-card border border-line bg-surface/50 p-4" data-testid="feed-item">
      <Link to={mediaTo} aria-hidden tabIndex={-1} className="w-[4.25rem] shrink-0">
        <Artwork src={item.media.posterSmallUrl} alt="" className="aspect-[2/3] w-full rounded-[8px] border border-line" />
      </Link>
      <div className="min-w-0 flex-1">
        <p className="flex flex-wrap items-center gap-x-2 gap-y-0.5 text-[13.5px] text-fg-muted">
          <span aria-hidden className="grid size-6 shrink-0 place-items-center rounded-full border border-line-strong bg-surface-raised text-[10px] font-semibold text-fg">
            {initials(item.author.displayName)}
          </span>
          <Link to={routes.user(item.author.id)} className="font-medium text-fg hover:underline">{item.author.displayName}</Link>
          <span className="text-fg-subtle">{timeAgo(item.createdAtUtc)}</span>
        </p>
        <p className="mt-1.5 flex flex-wrap items-baseline gap-x-2.5">
          <Link to={mediaTo} className="font-display text-[1.04rem] leading-tight font-semibold text-fg hover:underline">{item.media.title}</Link>
          {item.media.year !== null && <span className="text-[13px] text-fg-muted">{item.media.year}</span>}
          {item.rating !== null && (
            <span className="inline-flex items-center gap-1 text-[13px] font-medium text-fg" aria-label={`${item.rating} puan verdi`}>
              <Star aria-hidden className="size-3.5 fill-star text-star" /> {item.rating}/10
            </span>
          )}
        </p>
        {revealed ? (
          <p className="mt-2 text-[14px] leading-relaxed whitespace-pre-line text-fg/90">
            {item.body}
            {item.bodyTruncated && (
              <>
                …{' '}
                <Link to={`${mediaTo}#detail-audience`} className="font-medium text-fg underline underline-offset-4">Devamı</Link>
              </>
            )}
          </p>
        ) : (
          <button type="button" onClick={() => setRevealed(true)} className="mt-2 inline-flex items-center gap-2 text-[13.5px] text-fg-muted hover:text-fg">
            <EyeOff aria-hidden className="size-4" /> Spoiler içeriyor — göstermek için dokun
          </button>
        )}
      </div>
    </li>
  )
}
