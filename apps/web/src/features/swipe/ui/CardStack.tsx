import type { CSSProperties, Ref } from 'react'
import { cn } from '@/shared/lib/cn'
import type { SwipeCardData } from '../api/swipeApi'
import type { SwipeDecision } from '../model/deck'
import type { Decision } from '../model/gesture'
import { SwipeCard, type SwipeCardHandle } from './SwipeCard'

interface CardStackProps {
  deck: readonly SwipeCardData[]
  exiting: SwipeCardData | null
  topRef: Ref<SwipeCardHandle>
  onGesture: (decision: Decision) => void
  onDrag: (decision: SwipeDecision | null, strength: number) => void
  onExited: (id: string) => void
  onWatched: () => void
}

/*
 * Slot transforms read CSS variables set on the page root: --fan-x / --fan-r place the waiting cards,
 * --promote (0–1, live while dragging) lifts the next card toward the centre.
 */
const slotStyle: Record<'top' | 'next' | 'third', CSSProperties> = {
  top: { transform: 'rotate(var(--rest-rot))', zIndex: 30 },
  next: {
    transform:
      'translateX(calc(var(--fan-x) * (1 - var(--promote)))) translateY(calc(6% * (1 - var(--promote)))) rotate(calc(var(--fan-r) * (1 - var(--promote)))) scale(calc(0.78 + 0.18 * var(--promote)))',
    filter: 'brightness(calc(0.5 + 0.4 * var(--promote)))',
    zIndex: 20,
  },
  third: {
    transform: 'translateX(calc(-0.95 * var(--fan-x))) translateY(4%) rotate(calc(-1.15 * var(--fan-r))) scale(0.82)',
    filter: 'brightness(0.42)',
    zIndex: 10,
  },
}

export function CardStack({ deck, exiting, topRef, onGesture, onDrag, onExited, onWatched }: CardStackProps) {
  const order = ['top', 'next', 'third'] as const
  const slots: { card: SwipeCardData; slot: keyof typeof slotStyle | 'exiting' }[] = [
    ...(exiting ? [{ card: exiting, slot: 'exiting' as const }] : []),
    ...order.flatMap((slot, i) => (deck[i] ? [{ card: deck[i], slot }] : [])),
  ]

  return (
    <div className="relative aspect-(--card-ar) w-(--card-w)">
      {slots.map(({ card, slot }) => (
        <div
          key={card.media.id}
          style={slot === 'exiting' ? { ...slotStyle.top, zIndex: 40 } : slotStyle[slot]}
          className={cn(
            'absolute inset-0 transition-[transform,filter] duration-(--motion-slow) ease-emphasized',
            'in-data-[dragging=true]:transition-none',
          )}
        >
          <SwipeCard
            card={card}
            interactive={slot === 'top'}
            onGesture={onGesture}
            onDrag={onDrag}
            onExited={() => onExited(card.media.id)}
            onWatched={onWatched}
            {...(slot === 'top' ? { ref: topRef } : {})}
          />
        </div>
      ))}
    </div>
  )
}
