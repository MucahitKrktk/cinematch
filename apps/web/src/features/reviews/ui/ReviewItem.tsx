import { Ban, EyeOff, Flag, Pencil, Star } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import type { Review } from '@/entities/review/model'
import { useReviewMutations } from '../hooks/useReviews'
import { initials } from '@/features/auth/model/initials'
import { routes } from '@/shared/config/routes'
import { timeAgo } from '@/shared/lib/relativeTime'

interface ReviewItemProps {
  review: Review
  signedIn: boolean
  onEdit: () => void
  /** Asked to report someone else's review (guests are sent to login by the caller). */
  onReport: () => void
  onBlock: () => void
}

/** One review. A spoiler review stays hidden until the reader asks — except the author's own. */
export function ReviewItem({ review, signedIn, onEdit, onReport, onBlock }: ReviewItemProps) {
  const [revealed, setRevealed] = useState(!(review.containsSpoilers || review.spoilerSuspected) || review.isMine)
  const { save } = useReviewMutations(review.mediaId)
  const author = review.author.displayName

  return (
    <li className="rounded-card border border-line bg-surface/50 p-5" data-testid="review-item">
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
        <span aria-hidden className="grid size-9 shrink-0 place-items-center rounded-full border border-line-strong bg-surface-raised text-[12.5px] font-semibold text-fg">
          {initials(author)}
        </span>
        <div className="min-w-0 flex-1">
          <p className="flex flex-wrap items-center gap-x-2 text-[14.5px] font-medium text-fg">
            {signedIn && !review.isMine ? (
              <Link to={routes.user(review.author.id)} className="hover:underline">
                {author}
              </Link>
            ) : (
              <span>{author}</span>
            )}
            {review.isMine && <span className="rounded-full border border-line-strong px-2 py-0.5 text-[11.5px] font-normal text-fg-muted">Senin yorumun</span>}
          </p>
          <p className="text-[12.5px] text-fg-subtle">
            {timeAgo(review.createdAtUtc)}
            {review.isEdited && ' · düzenlendi'}
          </p>
        </div>
        {review.rating !== null && (
          <span className="inline-flex items-center gap-1 text-[13.5px] font-medium text-fg" aria-label={`${review.rating} puan verdi`}>
            <Star aria-hidden className="size-4 fill-star text-star" /> {review.rating}/10
          </span>
        )}
      </div>

      {revealed ? (
        <p className="mt-3 text-[14.5px] leading-relaxed whitespace-pre-line text-fg/90">{review.body}</p>
      ) : (
        <button type="button" onClick={() => setRevealed(true)} className="mt-3 inline-flex items-center gap-2 text-[14px] text-fg-muted hover:text-fg">
          <EyeOff aria-hidden className="size-4" /> {review.containsSpoilers ? 'Spoiler içeriyor' : 'Spoiler içerebilir'} — göstermek için dokun
        </button>
      )}

      {review.isMine && review.spoilerSuspected && (
        <p className="mt-3 text-[13px] text-fg-muted">
          Spoiler içerebileceği için diğer üyelere gizli gösteriliyor.{' '}
          <button
            type="button"
            disabled={save.isPending}
            onClick={() => save.mutate({ body: review.body, containsSpoilers: false, notSpoiler: true })}
            className="font-medium text-fg underline underline-offset-2 disabled:opacity-50"
          >
            Spoiler yok, gizlemeyi kaldır
          </button>
          {save.isError && <span role="alert"> Kaldırılamadı, tekrar dene.</span>}
        </p>
      )}

      {review.isHidden && (
        <p className="mt-3 text-[13px] text-fg-muted">Bu yorum topluluk kurallarına aykırı bulunduğu için kaldırıldı; yalnızca sen görüyorsun.</p>
      )}

      <div className="mt-3 flex justify-end gap-1">
        {signedIn && !review.isMine && (
          <button type="button" onClick={onBlock} aria-label={`${author} adlı üyeyi engelle`} className="inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-[12.5px] text-fg-subtle hover:bg-overlay-hover hover:text-fg-muted">
            <Ban aria-hidden className="size-3.5" /> Engelle
          </button>
        )}
        {review.isMine ? (
          <button type="button" onClick={onEdit} className="inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-[12.5px] text-fg-muted hover:bg-overlay-hover hover:text-fg">
            <Pencil aria-hidden className="size-3.5" /> Düzenle
          </button>
        ) : review.viewerReported ? (
          <span className="inline-flex items-center gap-1.5 px-2.5 py-1 text-[12.5px] text-fg-subtle">
            <Flag aria-hidden className="size-3.5" /> Bildirdin
          </span>
        ) : (
          <button type="button" onClick={onReport} className="inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-[12.5px] text-fg-subtle hover:bg-overlay-hover hover:text-fg-muted">
            <Flag aria-hidden className="size-3.5" /> Bildir
          </button>
        )}
      </div>
    </li>
  )
}
