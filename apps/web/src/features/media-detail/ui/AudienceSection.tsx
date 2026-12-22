import { MessageSquareQuote, PenLine, Star } from 'lucide-react'
import { useState } from 'react'
import { Link, useLocation } from 'react-router'
import { loginPathFor } from '@/features/auth/model/returnTo'
import { promptSignIn, signInReasons } from '@/features/auth/model/signInPrompt'
import { distributionRows, ratingLabel } from '@/features/reviews/model/reviewForm'
import { useCommunity, useReviewList } from '@/features/reviews/hooks/useReviews'
import { RatingControl } from '@/features/reviews/ui/RatingControl'
import { ReportDialog } from '@/features/reviews/ui/ReportDialog'
import { ReviewComposerDialog } from '@/features/reviews/ui/ReviewComposerDialog'
import { ReviewItem } from '@/features/reviews/ui/ReviewItem'
import { BlockDialog } from '@/features/social/ui/BlockDialog'
import { toReviewError } from '@/features/reviews/model/reviewForm'
import { Button } from '@/shared/ui/Button'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { FormAlert } from '@/shared/ui/FormAlert'
import { Skeleton } from '@/shared/ui/Skeleton'
import type { MediaDetail } from '../api/mediaDetailApi'
import { useRating } from '../hooks/useRating'
import { DetailSection } from './DetailSection'

const number = new Intl.NumberFormat('tr-TR')

/** "İzleyenler ne düşünüyor?": the community rating, the viewer's own rating, and the members' reviews (spoilers hidden until asked). */
export function AudienceSection({ detail }: { detail: MediaDetail }) {
  const signedIn = detail.userState !== null
  const location = useLocation()
  const community = useCommunity(detail.id)
  const reviews = useReviewList(detail.id)
  const [composer, setComposer] = useState(false)
  const [reporting, setReporting] = useState<string | null>(null)
  const [blocking, setBlocking] = useState<{ id: string; displayName: string } | null>(null)

  const items = reviews.data?.pages.flatMap((p) => p.items) ?? []
  const toLogin = () => promptSignIn(signInReasons.review)

  return (
    <DetailSection
      id="detail-audience"
      title="İzleyenler ne düşünüyor?"
      action={
        signedIn ? (
          <Button variant="secondary" size="sm" className="border-line-strong bg-surface text-fg" onClick={() => setComposer(true)}>
            <PenLine aria-hidden /> {community.data?.mine ? 'Yorumunu düzenle' : 'Yorum yaz'}
          </Button>
        ) : (
          <Link to={loginPathFor(location.pathname + location.search)} className={buttonVariants({ variant: 'ghost', size: 'sm' })}>
            Yorum yazmak için giriş yap
          </Link>
        )
      }
    >
      <div className="grid gap-8 lg:grid-cols-[20rem_minmax(0,1fr)]">
        <div className="space-y-6">
          <CommunityRating community={community} />
          {signedIn && <YourRating detail={detail} />}
        </div>

        <div>
          {reviews.isPending ? (
            <ReviewsSkeleton />
          ) : reviews.isError && items.length === 0 ? (
            <FormAlert>
              Yorumlar şu an yüklenemedi.{' '}
              <button type="button" onClick={() => void reviews.refetch()} className="underline underline-offset-2">
                Tekrar dene
              </button>
            </FormAlert>
          ) : items.length === 0 ? (
            <AudienceEmpty signedIn={signedIn} onWrite={() => setComposer(true)} />
          ) : (
            <>
              <ul className="space-y-4">
                {items.map((review) => (
                  <ReviewItem
                    key={review.id}
                    review={review}
                    signedIn={signedIn}
                    onEdit={() => setComposer(true)}
                    onReport={() => (signedIn ? setReporting(review.id) : toLogin())}
                    onBlock={() => setBlocking(review.author)}
                  />
                ))}
              </ul>
              {reviews.hasNextPage && (
                <div className="mt-6 flex justify-center">
                  <Button variant="secondary" className="border-line-strong bg-surface text-fg" disabled={reviews.isFetchingNextPage} onClick={() => void reviews.fetchNextPage()}>
                    {reviews.isFetchingNextPage ? 'Yükleniyor…' : 'Daha fazla yorum'}
                  </Button>
                </div>
              )}
            </>
          )}
        </div>
      </div>

      {signedIn && <ReviewComposerDialog open={composer} onClose={() => setComposer(false)} mediaId={detail.id} title={detail.title} review={community.data?.mine ?? null} />}
      {reporting && <ReportDialog open onClose={() => setReporting(null)} target={{ kind: 'review', reviewId: reporting }} />}
      {blocking && <BlockDialog user={blocking} onClose={() => setBlocking(null)} />}
    </DetailSection>
  )
}

function CommunityRating({ community }: { community: ReturnType<typeof useCommunity> }) {
  if (community.isPending) return <Skeleton className="h-40 w-full" />
  if (community.isError) return <p className="text-[13.5px] text-fg-muted">Topluluk puanı şu an yüklenemedi.</p>
  const { average, ratingCount, distribution, reviewCount } = community.data

  if (average === null) {
    return (
      <div>
        <p className="text-[12px] font-medium tracking-[0.12em] text-fg-subtle uppercase">Topluluk puanı</p>
        <p className="mt-2 text-[14px] leading-relaxed text-fg-muted">Henüz puan verilmedi. İlk puanı sen ver.</p>
        {reviewCount > 0 && <p className="mt-2 text-[13px] text-fg-subtle">{number.format(reviewCount)} yorum</p>}
      </div>
    )
  }

  return (
    <div>
      <p className="text-[12px] font-medium tracking-[0.12em] text-fg-subtle uppercase">Topluluk puanı</p>
      <p className="mt-2 flex items-baseline gap-2">
        <Star aria-hidden className="size-5 self-center fill-star text-star" />
        <span className="font-display text-[2.08rem] leading-none font-semibold text-fg">{average.toFixed(1)}</span>
        <span className="text-[13px] text-fg-muted">
          {number.format(ratingCount)} puan{reviewCount > 0 && ` · ${number.format(reviewCount)} yorum`}
        </span>
      </p>
      <ul className="mt-4 space-y-1" aria-label="Puan dağılımı">
        {distributionRows(distribution).map((row) => (
          <li key={row.rating} className="flex items-center gap-2 text-[12px] text-fg-subtle">
            <span className="w-4 text-right tabular-nums">{row.rating}</span>
            <span aria-hidden className="h-1.5 flex-1 overflow-hidden rounded-full bg-line">
              <span className="block h-full rounded-full bg-star/80" style={{ width: `${row.share * 100}%` }} />
            </span>
            <span className="w-6 tabular-nums">{row.count}</span>
          </li>
        ))}
      </ul>
    </div>
  )
}

function YourRating({ detail }: { detail: MediaDetail }) {
  const rating = useRating(detail.id)
  const value = detail.userState?.rating ?? null

  return (
    <div>
      <p className="text-[12px] font-medium tracking-[0.12em] text-fg-subtle uppercase">Senin puanın</p>
      <div className="mt-2 -ml-1">
        <RatingControl value={value} busy={rating.isPending} onChange={(next) => rating.mutate(next)} />
      </div>
      <p className="mt-1 text-[13px] text-fg-muted" aria-live="polite">
        {ratingLabel(value)}
      </p>
      {rating.isError ? (
        <p role="alert" className="mt-2 text-[12.5px] text-[#f08b8e] light:text-[#b42328]">{toReviewError(rating.error)}</p>
      ) : (
        value === null && <p className="mt-1 text-[12.5px] text-fg-subtle">Puanlamak yapımı izlendi olarak işaretler.</p>
      )}
    </div>
  )
}

function AudienceEmpty({ signedIn, onWrite }: { signedIn: boolean; onWrite: () => void }) {
  return (
    <div className="flex flex-col items-start gap-4 rounded-card border border-dashed border-line-strong p-6 sm:flex-row sm:items-center">
      <span className="grid size-11 shrink-0 place-items-center rounded-full bg-surface-raised text-fg-muted">
        <MessageSquareQuote aria-hidden className="size-5" />
      </span>
      <div className="flex-1">
        <p className="text-[15.5px] font-medium text-fg">Henüz yorum yok</p>
        <p className="mt-1 max-w-prose text-[14px] leading-relaxed text-fg-muted">
          İlk yorumu sen yaz; ne düşündüğünü, neyi sevdiğini ya da neyi sevmediğini paylaş. Spoiler içeren yorumlar gizli gösterilir.
        </p>
      </div>
      {signedIn && (
        <Button variant="secondary" className="border-line-strong bg-surface text-fg" onClick={onWrite}>
          <PenLine aria-hidden /> Yorum yaz
        </Button>
      )}
    </div>
  )
}

function ReviewsSkeleton() {
  return (
    <div className="space-y-4" aria-busy="true" aria-label="Yorumlar yükleniyor">
      {[0, 1].map((i) => (
        <div key={i} className="space-y-3 rounded-card border border-line p-5">
          <Skeleton className="h-5 w-40" />
          <Skeleton className="h-4 w-full" />
          <Skeleton className="h-4 w-2/3" />
        </div>
      ))}
    </div>
  )
}
