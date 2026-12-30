import { ChevronRight, Eye } from 'lucide-react'
import { Link } from 'react-router'
import { Fragment, useImperativeHandle, useLayoutEffect, useRef, type CSSProperties, type PointerEvent, type Ref } from 'react'
import { formatMediaMeta } from '@/entities/media/format'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'
import type { SwipeCardData } from '../api/swipeApi'
import type { SwipeDecision } from '../model/deck'
import { decisionLook } from '../model/look'
import { dragIntent, dragRotation, resolveGesture, type Decision } from '../model/gesture'
import { reasonText } from '@/entities/recommendation/reasonText'

export interface SwipeCardHandle {
  /** Animates the card out: sideways for "bana göre" / "bana göre değil", upwards for "sonra izle" and "zaten izledim". */
  exit: (decision: SwipeDecision) => void
  springBack: () => void
}

interface SwipeCardProps {
  card: SwipeCardData
  interactive: boolean
  /** Released past a threshold. The parent decides whether to commit (exit) or spring back. */
  onGesture: (decision: Decision) => void
  /** Live drag intent, for promoting the next card. */
  onDrag: (decision: SwipeDecision | null, strength: number) => void
  onExited: () => void
  /** "Zaten izledim" in the corner: the one answer that is not a direction. */
  onWatched: () => void
  ref?: Ref<SwipeCardHandle>
}

type Phase = 'idle' | 'dragging' | 'exiting'

const EXIT_ROTATION = 16
const intents: SwipeDecision[] = ['like', 'dislike', 'watched', 'watchlist']

/**
 * Draggable poster card. Transforms are written straight to the DOM during a drag so pointer
 * movement never re-renders React; durations/easings come from the motion tokens (reduced-motion aware).
 */
export function SwipeCard({ card, interactive, onGesture, onDrag, onExited, onWatched, ref }: SwipeCardProps) {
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
        'relative size-full touch-none overflow-hidden rounded-[34px] bg-surface shadow-lift select-none will-change-transform',
        interactive ? 'cursor-grab active:cursor-grabbing' : 'pointer-events-none',
      )}
    >
      <Artwork src={media.posterUrl} alt="" draggable={false} loading="eager" className="absolute inset-0 size-full" />
      <div className="absolute inset-0 rounded-[inherit] bg-[linear-gradient(180deg,rgb(8_9_11/0.35)_0%,transparent_20%,transparent_44%,rgb(8_9_11/0.7)_74%,rgb(8_9_11/0.92)_100%)] shadow-[inset_0_0_0_1px_rgb(255_255_255/0.16)]" />
      <Verdict />

      {interactive && (
        <button
          type="button"
          data-no-drag
          onClick={onWatched}
          className="glass-piece absolute top-4 right-4 inline-flex h-11 items-center gap-2 rounded-full px-4.5 text-[15px] font-semibold text-media-fg transition-transform duration-(--motion-fast) hover:bg-white/20 active:scale-95"
        >
          <Eye aria-hidden className="size-[18px]" /> {decisionLook.watched.label}
        </button>
      )}

      <div className="absolute inset-x-0 bottom-0 p-6 sm:p-7">
        <h2 className="line-clamp-3 text-[clamp(1.9rem,3.2vw,2.75rem)] leading-[1.04] font-bold tracking-[-0.03em] text-balance text-media-fg">{media.title}</h2>
        <p className="mt-2 text-[15.5px] font-medium text-media-fg">
          {[formatMediaMeta(media), media.genres.slice(0, 2).join(', ')].filter(Boolean).join(' · ')}
        </p>
        <p className="mt-2 text-[15px] leading-snug text-media-muted">
          <span className="font-semibold text-media-fg">Sana %{card.matchPercent} uygun.</span> {reasonText(card.reason, card.confidence)}
        </p>
        {interactive && (
          <Link
            to={routes.media(media)}
            data-no-drag
            draggable={false}
            className="mt-2.5 -ml-1 inline-flex items-center gap-0.5 rounded-full px-1 py-0.5 text-[15px] font-semibold text-media-fg underline-offset-4 hover:underline"
          >
            Ayrıntılar <ChevronRight aria-hidden className="size-4" />
          </Link>
        )}
      </div>
    </div>
  )
}

/**
 * What letting go will do, stamped on the card itself: green on the way right, red on the way left, blue upwards. The
 * colour floods in from the side that stays in view, the stamp sits there at a tilt, and it turns white once the drag
 * counts. Under reduced motion it only fades in.
 */
function Verdict() {
  const place: Record<SwipeDecision, { from: string; stamp: string }> = {
    like: { from: 'to bottom right', stamp: 'left-6 top-[17%] -rotate-12 origin-top-left items-start [--i:var(--intent-like,0)]' },
    dislike: { from: 'to bottom left', stamp: 'right-6 top-[17%] rotate-12 origin-top-right items-end [--i:var(--intent-dislike,0)]' },
    watchlist: { from: 'to top', stamp: 'inset-x-0 top-[22%] items-center [--i:var(--intent-watchlist,0)]' },
    watched: { from: 'to top', stamp: 'inset-x-0 top-[22%] items-center [--i:var(--intent-watched,0)]' },
  }
  return (
    <div aria-hidden className="pointer-events-none absolute inset-0 z-10">
      {intents.map((d) => {
        const { Icon, solid, color, label } = decisionLook[d]
        const icon = <Icon className={cn('size-14', solid && 'fill-current')} strokeWidth={2.4} />
        const wash = [86, 46, 6].map((a) => `color-mix(in srgb, ${color} ${a}%, transparent)`)
        return (
          <Fragment key={d}>
            <span
              className="absolute inset-0 opacity-(--wash)"
              style={{ '--wash': `var(--intent-${d}, 0)`, backgroundImage: `linear-gradient(${place[d].from}, ${wash[0]}, ${wash[1]} 42%, ${wash[2]})` } as CSSProperties}
            />
            <span
              className={cn(
                'absolute flex scale-[calc(0.55+0.5*var(--i))] flex-col gap-3 opacity-[calc(var(--i)*1.8)] [--armed:clamp(0,(var(--i)-0.96)*25,1)] motion-reduce:scale-100',
                place[d].stamp,
              )}
            >
              <span className="relative grid size-28 place-items-center rounded-full text-white shadow-lift" style={{ backgroundColor: color }}>
                {icon}
                <span className="absolute inset-0 grid place-items-center rounded-full bg-white opacity-(--armed)" style={{ color }}>
                  {icon}
                </span>
              </span>
              <span className="text-[27px] leading-none font-bold tracking-[-0.02em] whitespace-nowrap text-white [text-shadow:0_1px_14px_rgb(0_0_0/0.45)]">{label}</span>
            </span>
          </Fragment>
        )
      })}
    </div>
  )
}
