import { useId, useRef, useState, type FormEvent } from 'react'
import { Button } from '@/shared/ui/Button'
import { Dialog } from '@/shared/ui/Dialog'
import { FormAlert } from '@/shared/ui/FormAlert'
import type { ReportReason } from '../api/reviewsApi'
import { useReviewMutations } from '../hooks/useReviews'
import { reportReasons, toReviewError } from '../model/reviewForm'

export const REPORT_NOTE_MAX = 300

interface Props {
  open: boolean
  onClose: () => void
  mediaId: string
  reviewId: string
}

export function ReportDialog({ open, onClose, mediaId, reviewId }: Props) {
  const firstRef = useRef<HTMLInputElement>(null)
  return (
    <Dialog open={open} onClose={onClose} initialFocus={firstRef} title="Yorumu bildir" description="Bildirimler incelenmek üzere kaydedilir; yorum şimdilik herkese görünür kalır.">
      {open && <ReportForm mediaId={mediaId} reviewId={reviewId} onClose={onClose} firstRef={firstRef} />}
    </Dialog>
  )
}

function ReportForm({ mediaId, reviewId, onClose, firstRef }: Omit<Props, 'open'> & { firstRef: React.RefObject<HTMLInputElement | null> }) {
  const { report } = useReviewMutations(mediaId)
  const [reason, setReason] = useState<ReportReason | null>(null)
  const [note, setNote] = useState('')
  const [error, setError] = useState<string | null>(null)
  const noteId = useId()

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (report.isPending) return
    if (!reason) return setError('Bir neden seç.')
    setError(null)
    report.mutate({ reviewId, reason, note }, { onSuccess: onClose, onError: (e) => setError(toReviewError(e)) })
  }

  return (
    <form onSubmit={submit} noValidate className="space-y-5">
      {error && <FormAlert>{error}</FormAlert>}
      <fieldset className="space-y-2.5">
        <legend className="mb-1 text-[13px] font-medium text-fg-muted">Neden bildiriyorsun?</legend>
        {reportReasons.map((r, i) => (
          <label key={r.value} className="flex cursor-pointer items-center gap-3 text-[14.5px] text-fg">
            <input
              ref={i === 0 ? firstRef : undefined}
              type="radio"
              name="report-reason"
              value={r.value}
              checked={reason === r.value}
              onChange={() => setReason(r.value)}
              className="size-4 accent-[var(--color-cream)]"
            />
            {r.label}
          </label>
        ))}
      </fieldset>
      <div className="flex flex-col gap-2">
        <label htmlFor={noteId} className="text-[13px] font-medium text-fg-muted">
          Not <span className="font-normal text-fg-subtle">(isteğe bağlı)</span>
        </label>
        <textarea
          id={noteId}
          value={note}
          onChange={(e) => setNote(e.target.value)}
          maxLength={REPORT_NOTE_MAX}
          rows={3}
          className="w-full resize-none rounded-control border border-line bg-surface/70 px-4 py-3 text-[15px] text-fg backdrop-blur-md hover:border-line-strong focus:border-fg-muted focus:bg-surface focus:outline-none"
        />
      </div>
      <div className="flex justify-end gap-2.5">
        <Button variant="ghost" onClick={onClose} disabled={report.isPending}>
          Vazgeç
        </Button>
        <Button type="submit" variant="primary" disabled={report.isPending}>
          {report.isPending ? 'Gönderiliyor…' : 'Bildir'}
        </Button>
      </div>
    </form>
  )
}
