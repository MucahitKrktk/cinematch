import { Heart } from 'lucide-react'
import { cn } from '@/shared/lib/cn'
import type { DeckState } from '../model/deck'
import { decisionLook } from '../model/look'

/** One line under the card: what the last answer did, and after "Zaten izledim" the question that follows it. */
export function DecisionStatus({ last, onLove }: { last: DeckState['last']; onLove: () => void }) {
  const look = last && decisionLook[last.decision]
  return (
    <div className="flex h-10 w-full max-w-md items-center justify-center gap-2.5 text-[14.5px] text-fg-muted">
      <p role="status" className="flex min-w-0 items-center gap-1.5">
        {last && look && (
          <>
            <span aria-hidden className="mr-1 grid size-7 shrink-0 place-items-center rounded-full text-white" style={{ backgroundColor: look.color }}>
              <look.Icon className={cn('size-3.5', look.solid && 'fill-current')} />
            </span>
            <span className="truncate font-semibold text-fg">{last.title}</span>
            <span className="shrink-0">{look.done}</span>
          </>
        )}
      </p>
      {last?.decision === 'watched' && (
        <button
          type="button"
          onClick={onLove}
          aria-pressed={last.loved}
          aria-label={`Sevdin mi? ${last.title}`}
          className="glass-piece inline-flex h-10 shrink-0 items-center gap-1.5 rounded-full px-4 font-semibold text-fg transition-transform duration-(--motion-fast) hover:bg-white/20 active:scale-95"
        >
          <Heart aria-hidden className={cn('size-4', last.loved && 'fill-current')} /> {last.loved ? 'Sevdin' : 'Sevdin mi?'}
        </button>
      )}
    </div>
  )
}
