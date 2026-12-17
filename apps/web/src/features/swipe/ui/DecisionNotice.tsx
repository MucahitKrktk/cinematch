import { X } from 'lucide-react'
import type { Notice } from '../model/deck'

/** Interaction failures are surfaced, and the card is back on top — client state stays truthful. */
export function DecisionNotice({ notice, onDismiss }: { notice: Notice; onDismiss: () => void }) {
  const message =
    notice.kind === 'decision-failed'
      ? `“${notice.title}” için kararın kaydedilemedi; kart geri getirildi.`
      : `“${notice.title}” izleyeceklerinde güncellenemedi.`

  return (
    <div
      role="alert"
      className="flex w-full max-w-(--card-w) animate-rise-in items-center gap-3 rounded-control border border-dislike/30 bg-[#1d1011]/85 px-4 py-2.5 text-[13px] text-[#f4b1b3] backdrop-blur-md light:bg-dislike/10 light:text-[#b42328]"
    >
      <span className="flex-1">{message}</span>
      <button type="button" onClick={onDismiss} aria-label="Kapat" className="grid size-7 place-items-center rounded-full hover:bg-white/10">
        <X aria-hidden className="size-4" />
      </button>
    </div>
  )
}
