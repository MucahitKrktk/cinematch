import { EyeOff, Star } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { useMyReviews } from '@/features/reviews/hooks/useReviews'
import type { MyReview } from '@/features/reviews/api/reviewsApi'
import { routes } from '@/shared/config/routes'
import { timeAgo } from '@/shared/lib/relativeTime'
import { Artwork } from '@/shared/ui/Artwork'
import { Button } from '@/shared/ui/Button'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { FormAlert } from '@/shared/ui/FormAlert'
import { Skeleton } from '@/shared/ui/Skeleton'

/** "Yorumlarım": the viewer's own reviews, most recently changed first. Editing happens on the title's page. */
export function MyReviews() {
  const query = useMyReviews()
  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  const total = query.data?.pages[0]?.totalCount ?? 0

  return (
    <section aria-labelledby="my-reviews" className="animate-rise-in px-(--gutter) pb-20">
      <h2 id="my-reviews" className="text-section font-semibold text-fg">
        Yorumlarım{total > 0 && <span className="ml-2 text-[1rem] font-normal text-fg-muted">{total}</span>}
      </h2>

      <div className="mt-5">
        {query.isPending ? (
          <div className="space-y-3" aria-busy="true" aria-label="Yorumlar yükleniyor">
            {[0, 1].map((i) => <Skeleton key={i} className="h-28 w-full max-w-3xl" />)}
          </div>
        ) : query.isError && items.length === 0 ? (
          <FormAlert>
            Yorumların şu an yüklenemedi.{' '}
            <button type="button" onClick={() => void query.refetch()} className="underline underline-offset-2">Tekrar dene</button>
          </FormAlert>
        ) : items.length === 0 ? (
          <div className="flex max-w-3xl flex-col items-start gap-4 rounded-card border border-dashed border-line-strong p-6 sm:flex-row sm:items-center sm:justify-between">
            <p className="text-[14.5px] text-fg-muted">Henüz bir yorum yazmadın. İzlediğin bir yapımın sayfasından düşüncelerini paylaşabilirsin.</p>
            <Link to={routes.discover} className={buttonVariants({ variant: 'secondary', className: 'border-line-strong bg-surface text-fg' })}>Keşfet</Link>
          </div>
        ) : (
          <>
            <ul className="max-w-3xl space-y-3">
              {items.map((review) => <MyReviewRow key={review.id} review={review} />)}
            </ul>
            {query.hasNextPage && (
              <div className="mt-6 max-w-3xl">
                <Button variant="secondary" className="border-line-strong bg-surface text-fg" disabled={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
                  {query.isFetchingNextPage ? 'Yükleniyor…' : 'Daha fazla göster'}
                </Button>
              </div>
            )}
          </>
        )}
      </div>
    </section>
  )
}

function MyReviewRow({ review }: { review: MyReview }) {
  const [revealed, setRevealed] = useState(!review.containsSpoilers)
  return (
    <li className="flex gap-4 rounded-card border border-line bg-surface/40 p-3.5 sm:p-4">
      <Link to={routes.media({ id: review.mediaId, type: review.type, title: review.title })} aria-hidden tabIndex={-1} className="w-14 shrink-0 sm:w-16">
        <Artwork src={review.posterSmallUrl} alt="" className="aspect-[2/3] w-full rounded-lg" />
      </Link>
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-baseline justify-between gap-x-3">
          <Link to={`${routes.media({ id: review.mediaId, type: review.type, title: review.title })}#detail-audience`} className="font-medium text-fg hover:underline">
            {review.title}
            {review.year && <span className="font-normal text-fg-muted"> ({review.year})</span>}
          </Link>
          {review.rating !== null && (
            <span className="inline-flex items-center gap-1 text-[13px] font-medium text-fg" aria-label={`${review.rating} puan verdin`}>
              <Star aria-hidden className="size-3.5 fill-star text-star" /> {review.rating}/10
            </span>
          )}
        </div>
        <p className="text-[12.5px] text-fg-subtle">
          {timeAgo(review.updatedAtUtc)}
          {review.isEdited && ' · düzenlendi'}
          {review.isHidden && ' · kurallara aykırı bulunduğu için kaldırıldı'}
        </p>
        {revealed ? (
          <p className="mt-2 line-clamp-3 text-[14px] leading-relaxed whitespace-pre-line text-fg/90">{review.body}</p>
        ) : (
          <button type="button" onClick={() => setRevealed(true)} className="mt-2 inline-flex items-center gap-2 text-[13.5px] text-fg-muted hover:text-fg">
            <EyeOff aria-hidden className="size-4" /> Spoiler içeriyor — göstermek için dokun
          </button>
        )}
        <Link to={`${routes.media({ id: review.mediaId, type: review.type, title: review.title })}#detail-audience`} className="mt-2 inline-block text-[12.5px] text-fg-muted underline-offset-4 hover:text-fg hover:underline">
          Yorumu düzenle
        </Link>
      </div>
    </li>
  )
}
