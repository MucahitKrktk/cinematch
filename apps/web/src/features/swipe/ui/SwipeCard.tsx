import { ArrowUpRight, Star, Target } from 'lucide-react'
import { Link } from 'react-router'
import { useImperativeHandle, useLayoutEffect, useRef, type PointerEvent, type Ref } from 'react'
import { formatMediaMeta, formatRating } from '@/entities/media/format'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'
import type { SwipeCardData } from '../api/swipeApi'
import type { SwipeDecision } from '../model/deck'
import { decisionLook } from '../model/look'
import { dragIntent, dragRotation, resolveGesture, type Decision } from '../model/gesture'
import { reasonText } from '@/entities/recommendation/reasonText'

export interface SwipeCardHandle {
  /** Animates the card out: sideways for like/dislike, upwards for "izledim" and for the watchlist button. */
  exit: (decision: SwipeDecision) => void
  springBack: () => void
}

interface SwipeCardProps {
  card: SwipeCardData
  interactive: boolean
  /** Released past a threshold. The parent decides whether to commit (exit) or spring back. */
  onGesture: (decision: Decision) => void
  /** Live drag intent for button highlighting and next-card promotion. */
  onDrag: (decision: SwipeDecision | null, strength: number) => void
  onExited: () => void
  ref?: Ref<SwipeCardHandle>
}

type Phase = 'idle' | 'dragging' | 'exiting'

const EXIT_ROTATION = 16
const intents: SwipeDecision[] = ['like', 'dislike', 'watched', 'watchlist']

/**
 * Draggable poster card. Transforms are written straight to the DOM during a drag so pointer
 * movement never re-renders React; durations/easings come from the motion tokens (reduced-motion aware).
 */
export function SwipeCard({ card, interactive, onGesture, onDrag, onExited, ref }: SwipeCardProps) {
  const element = useRef<HTMLDivElement>(null)
  const drag = useRef({ phase: 'idle' as Phase, pointerId: -1, x: 0, y: 0, dx: 0, dy: 0, vx: 0, vy: 0, t: 0 })
  const { media } = card

  const paint = (dx: number, dy: number, rotation: number, transition: string | null) => {
    const node = element.current
    if (!node) return
    node.style.transition = transition ?? 'none'
    node.style.transform = `translate3d(${dx}px, ${dy}px, 0) rotate(${rotation}deg)`
  }

  const setIntent = (decision: SwipeDecision | null, strength: number) => {
    const node = element.current
    if (!node) return
    for (const d of intents) node.style.setProperty(`--intent-${d}`, d === decision ? String(strength) : '0')
    onDrag(decision, strength)
  }

  const springBack = () => {
    drag.current.phase = 'idle'
    setIntent(null, 0)
    paint(0, 0, 0, 'transform var(--motion-slow) var(--ease-emphasized)')
  }

  const exit = (decision: SwipeDecision) => {
    const node = element.current
    if (!node || drag.current.phase === 'exiting') return
    drag.current.phase = 'exiting'
    setIntent(decision, 1)
    const { dx, dy } = drag.current
    const width = window.innerWidth
    const height = window.innerHeight
    const [x, y, r] =
      decision === 'watchlist' || decision === 'watched'
        ? [dx * 0.4, -(height + node.offsetHeight), dragRotation(dx)]
        : [(decision === 'like' ? 1 : -1) * (width * 0.6 + node.offsetWidth), dy + 40, (decision === 'like' ? 1 : -1) * EXIT_ROTATION]

    let done = false
    const finish = () => {
      if (done) return
      done = true
      onExited()
    }
    node.addEventListener('transitionend', finish, { once: true })
    window.setTimeout(finish, 700) // safety net (reduced motion / interrupted transition)
    paint(x, y, r, 'transform var(--motion-slow) var(--ease-exit), opacity var(--motion-slow) var(--ease-exit)')
    node.style.opacity = '0.2'
  }

  useImperativeHandle(ref, () => ({ exit, springBack }))

  // Becoming the top card again (e.g. restored after a failed save) always starts from rest.
  useLayoutEffect(() => {
    const node = element.current
    if (!interactive || !node || drag.current.phase === 'idle') return
    drag.current.phase = 'idle'
    node.style.opacity = ''
    for (const d of intents) node.style.setProperty(`--intent-${d}`, '0')
    node.style.transition = 'transform var(--motion-slow) var(--ease-emphasized), opacity var(--motion-slow) var(--ease-emphasized)'
    node.style.transform = 'translate3d(0, 0, 0) rotate(0deg)'
  }, [interactive])

  const onPointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (!interactive || drag.current.phase !== 'idle' || (event.pointerType === 'mouse' && event.button !== 0)) return
    // Controls inside the card (the detail link) never start a drag, and a drag never becomes a click on them.
    if ((event.target as HTMLElement).closest('[data-no-drag]')) return
    event.currentTarget.setPointerCapture(event.pointerId)
    drag.current = { phase: 'dragging', pointerId: event.pointerId, x: event.clientX, y: event.clientY, dx: 0, dy: 0, vx: 0, vy: 0, t: event.timeStamp }
  }

  const onPointerMove = (event: PointerEvent<HTMLDivElement>) => {
    const d = drag.current
    if (d.phase !== 'dragging' || event.pointerId !== d.pointerId) return
    const dx = event.clientX - d.x
    const dy = event.clientY - d.y
    const dt = Math.max(1, event.timeStamp - d.t)
    // Exponential smoothing keeps release velocity stable across uneven event timing.
    d.vx = 0.7 * ((dx - d.dx) / dt) + 0.3 * d.vx
    d.vy = 0.7 * ((dy - d.dy) / dt) + 0.3 * d.vy
    d.dx = dx
    d.dy = dy
    d.t = event.timeStamp
    paint(dx, dy, dragRotation(dx), null)
    const intent = dragIntent({ dx, dy })
    setIntent(intent.decision, intent.strength)
  }

  const onPointerUp = (event: PointerEvent<HTMLDivElement>) => {
    const d = drag.current
    if (d.phase !== 'dragging' || event.pointerId !== d.pointerId) return
    const decision = event.type === 'pointercancel' ? null : resolveGesture(d)
    if (decision) onGesture(decision)
    else springBack()
  }

  return (
    <div
      ref={element}
      onPointerDown={onPointerDown}
      onPointerMove={onPointerMove}
      onPointerUp={onPointerUp}
      onPointerCancel={onPointerUp}
      aria-hidden={!interactive}
      className={cn(
        'relative aspect-[2/3] w-full touch-none overflow-hidden rounded-[18px] border border-white/12 bg-surface shadow-lift select-none will-change-transform',
        interactive ? 'cursor-grab active:cursor-grabbing' : 'pointer-events-none',
      )}
    >
      <Artwork src={media.posterUrl} alt="" draggable={false} loading="eager" className="absolute inset-0 size-full" />
      <div className="absolute inset-0 bg-[linear-gradient(180deg,rgb(8_9_11/0.55)_0%,transparent_22%,transparent_38%,rgb(8_9_11/0.72)_62%,rgb(8_9_11/0.97)_100%)]" />

      {/* Drag feedback: the direction's colour washes over the card, strongest at the edge it is heading for. */}
      <div className="pointer-events-none absolute inset-0 bg-[linear-gradient(270deg,rgb(63_191_127/0.62),rgb(63_191_127/0.18)_70%)] opacity-(--intent-like,0)" />
      <div className="pointer-events-none absolute inset-0 bg-[linear-gradient(90deg,rgb(229_72_77/0.62),rgb(229_72_77/0.18)_70%)] opacity-(--intent-dislike,0)" />
      <div className="pointer-events-none absolute inset-0 bg-[linear-gradient(180deg,rgb(244_183_64/0.62),rgb(244_183_64/0.18)_70%)] opacity-(--intent-watched,0)" />
      <div className="pointer-events-none absolute inset-0 bg-[linear-gradient(180deg,rgb(76_141_255/0.62),rgb(76_141_255/0.18)_70%)] opacity-(--intent-watchlist,0)" />
      <IntentStamp />

      <div className="absolute inset-x-0 top-0 flex items-start justify-between gap-3 p-4">
        <p className="min-w-0 text-[13px] leading-snug font-medium text-media-fg">
          <span className="sr-only">Türler: </span>
          {media.genres.slice(0, 3).join(' · ')}
        </p>
        {media.rating && (
          <p className="shrink-0 text-right leading-none text-media-fg">
            <span className="inline-flex items-center gap-1.5 text-[20px] font-semibold tabular-nums">
              <Star aria-hidden className="size-[18px] fill-star text-star" />
              {formatRating(media.rating.value)}
            </span>
            <span className="mt-1 block text-[11px] text-media-muted">({media.rating.source})</span>
          </p>
        )}
      </div>

      <div className="absolute inset-x-0 bottom-0 p-5 sm:p-6">
        <h2 className="font-display text-[clamp(1.52rem,2.56vw,2.08rem)] leading-[1.1] font-semibold text-balance text-media-fg">{media.title}</h2>
        <p className="mt-2 flex items-center justify-between gap-3 text-[14px] text-media-muted">
          <span>{formatMediaMeta(media)}</span>
          {interactive && (
            <Link
              to={routes.media(media)}
              data-no-drag
              draggable={false}
              className="inline-flex items-center gap-1 rounded-full border border-white/15 bg-media-scrim/45 px-3 py-1 text-[12.5px] text-media-fg backdrop-blur-md transition-colors duration-(--motion-fast) hover:border-white/35"
            >
              Detaylar <ArrowUpRight aria-hidden className="size-3.5" />
            </Link>
          )}
        </p>
        {card.overview && <p className="mt-2.5 line-clamp-2 text-[14.5px] leading-snug text-media-fg/90">{card.overview}</p>}

        <div className="mt-4 flex items-start gap-3 rounded-[14px] border border-white/10 bg-media-scrim/60 p-3.5 backdrop-blur-md">
          <span className="grid size-9 shrink-0 place-items-center rounded-full border border-match/30 bg-match-bg text-match">
            <Target aria-hidden className="size-[18px]" />
          </span>
          <div className="min-w-0">
            <p className="text-[16px] font-semibold text-media-fg">%{card.matchPercent} sana uygun</p>
            <p className="mt-0.5 text-[12.5px] leading-snug text-media-muted">{reasonText(card.reason, card.confidence)}</p>
          </div>
        </div>
      </div>
    </div>
  )
}

/**
 * What letting go will do, growing with the drag: a coloured disc with the icon (+ adds to your taste, − removes the title)
 * and the word under it. Sideways it sits on the trailing side, so it stays in view as the card moves out.
 */
function IntentStamp() {
  const place: Record<SwipeDecision, string> = {
    like: 'top-[22%] left-6 [--i:var(--intent-like,0)] [--tone:var(--color-like)]',
    dislike: 'top-[22%] right-6 [--i:var(--intent-dislike,0)] [--tone:var(--color-dislike)]',
    watched: 'top-[24%] left-1/2 -translate-x-1/2 [--i:var(--intent-watched,0)] [--tone:var(--color-star)]',
    watchlist: 'top-[24%] left-1/2 -translate-x-1/2 [--i:var(--intent-watchlist,0)] [--tone:var(--color-watchlist)]',
  }
  return (
    <div aria-hidden className="pointer-events-none">
      {intents.map((d) => {
        const { Icon, label, sign } = decisionLook[d]
        return (
          <span key={d} className={cn('absolute z-10 flex flex-col items-center gap-3 opacity-(--i)', place[d])}>
            <span className="relative grid size-24 scale-[calc(0.55+0.45*var(--i))] place-items-center rounded-full bg-(--tone) text-media-scrim shadow-[0_12px_40px_rgb(0_0_0/0.45)] motion-reduce:hidden">
              <Icon className="size-11" strokeWidth={2.2} />
              {sign && (
                <span className="absolute -top-1 -right-1 grid size-9 place-items-center rounded-full bg-media-fg text-[26px] leading-none font-semibold text-media-scrim">
                  {sign}
                </span>
              )}
            </span>
            <span className="rounded-full border-2 border-(--tone) bg-media-scrim/80 px-4 py-1.5 text-[17px] font-semibold text-media-fg">{label}</span>
          </span>
        )
      })}
    </div>
  )
}
