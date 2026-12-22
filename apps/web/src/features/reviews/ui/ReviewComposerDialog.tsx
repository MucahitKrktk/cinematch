import { useId, useRef, useState, type FormEvent } from 'react'
import { REVIEW_MAX_LENGTH, type Review } from '@/entities/review/model'
import { cn } from '@/shared/lib/cn'
import { Button } from '@/shared/ui/Button'
import { Dialog } from '@/shared/ui/Dialog'
import { FormAlert } from '@/shared/ui/FormAlert'
import { useReviewMutations } from '../hooks/useReviews'
import { toReviewError, validateReviewBody } from '../model/reviewForm'

interface Props {
  open: boolean
  onClose: () => void
  mediaId: string
  title: string
  /** The viewer's existing review: edit (and delete) instead of write. */
  review: Review | null
}

export function ReviewComposerDialog({ open, onClose, mediaId, title, review }: Props) {
  const bodyRef = useRef<HTMLTextAreaElement>(null)
  return (
    <Dialog
      open={open}
      onClose={onClose}
      initialFocus={bodyRef}
      title={review ? 'Yorumunu düzenle' : 'Yorum yaz'}
      description={`${title} hakkında ne düşündüğünü anlat.`}
    >
      {/* Remounted per opening, so the fields start from the saved review every time. */}
      {open && <ComposerForm mediaId={mediaId} review={review} onClose={onClose} bodyRef={bodyRef} />}
    </Dialog>
  )
}

function ComposerForm({ mediaId, review, onClose, bodyRef }: Pick<Props, 'mediaId' | 'review' | 'onClose'> & { bodyRef: React.RefObject<HTMLTextAreaElement | null> }) {
  const { save, remove } = useReviewMutations(mediaId)
  const [body, setBody] = useState(review?.body ?? '')
  const [spoilers, setSpoilers] = useState(review?.containsSpoilers ?? false)
  const [error, setError] = useState<string | null>(null)
  const [confirmingDelete, setConfirmingDelete] = useState(false)
  const bodyId = useId()
  const busy = save.isPending || remove.isPending
  // Synchronous lock: a second Enter/tap can arrive before the "saving" render.
  const inFlight = useRef(false)
  const length = body.trim().length

  const fail = (e: unknown) => {
    inFlight.current = false
    setError(toReviewError(e))
  }

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (inFlight.current) return
    const problem = validateReviewBody(body)
    if (problem) return setError(problem)
    setError(null)
    inFlight.current = true
    save.mutate({ body: body.trim(), containsSpoilers: spoilers }, { onSuccess: onClose, onError: fail })
  }

  const confirmDelete = () => {
    if (inFlight.current) return
    setError(null)
    inFlight.current = true
    remove.mutate(undefined, { onSuccess: onClose, onError: fail })
  }

  return (
    <form onSubmit={submit} noValidate className="space-y-5">
      {error && <FormAlert>{error}</FormAlert>}
      <div className="flex flex-col gap-2">
        <label htmlFor={bodyId} className="text-[13px] font-medium text-fg-muted">
          Yorumun
        </label>
        <textarea
          ref={bodyRef}
          id={bodyId}
          value={body}
          onChange={(e) => setBody(e.target.value)}
          maxLength={REVIEW_MAX_LENGTH}
          rows={7}
          aria-describedby={`${bodyId}-count`}
          className={cn(
            'w-full resize-y rounded-control border border-line bg-surface/70 px-4 py-3 text-[15px] leading-relaxed text-fg backdrop-blur-md placeholder:text-fg-subtle',
            'transition-[border-color,background-color] duration-(--motion-fast) ease-standard hover:border-line-strong focus:border-fg-muted focus:bg-surface focus:outline-none',
          )}
          placeholder="Hikâyesi, oyunculukları, seni nasıl hissettirdi…"
        />
        <p id={`${bodyId}-count`} className="text-right text-[12.5px] text-fg-subtle tabular-nums">
          {length}/{REVIEW_MAX_LENGTH}
        </p>
      </div>

      <label className="flex cursor-pointer items-start gap-3 text-[14px] text-fg">
        <input type="checkbox" checked={spoilers} onChange={(e) => setSpoilers(e.target.checked)} className="mt-1 size-4 accent-[var(--color-cream)]" />
        <span>
          Spoiler içeriyor
          <span className="block text-[12.5px] text-fg-subtle">İşaretlersen yorum, okuyan kişi göstermeyi seçene kadar gizli kalır.</span>
        </span>
      </label>

      {confirmingDelete ? (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-control border border-dislike/30 bg-dislike/10 px-4 py-3">
          <p className="text-[14px] text-fg">Yorumun kalıcı olarak silinecek.</p>
          <div className="flex gap-2">
            <Button variant="ghost" size="sm" onClick={() => setConfirmingDelete(false)} disabled={busy}>
              Vazgeç
            </Button>
            <Button size="sm" className="border-dislike/50 bg-dislike/15 text-[#f4a3a6] hover:bg-dislike/25 light:text-[#b42328]" onClick={confirmDelete} disabled={busy}>
              {remove.isPending ? 'Siliniyor…' : 'Evet, sil'}
            </Button>
          </div>
        </div>
      ) : (
        <div className="flex flex-wrap items-center justify-between gap-3">
          {review ? (
            <Button variant="ghost" onClick={() => setConfirmingDelete(true)} disabled={busy} className="hover:text-[#f4a3a6] light:hover:text-[#b42328]">
              Yorumu sil
            </Button>
          ) : (
            <span />
          )}
          <div className="flex gap-2.5">
            <Button variant="ghost" onClick={onClose} disabled={busy}>
              Vazgeç
            </Button>
            <Button type="submit" variant="primary" disabled={busy}>
              {save.isPending ? 'Kaydediliyor…' : review ? 'Güncelle' : 'Yorumu gönder'}
            </Button>
          </div>
        </div>
      )}
    </form>
  )
}
