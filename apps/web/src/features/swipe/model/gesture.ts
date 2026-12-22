import { swipe } from '@/shared/motion/tokens'

/** What a drag can mean: right "beğendim", left "beğenmedim", up "izledim". Adding to the watchlist is a button, never a gesture. */
export type Decision = 'like' | 'dislike' | 'watched'

export interface DragSample {
  dx: number
  dy: number
  /** Release velocity in px/ms (positive = right/down). */
  vx: number
  vy: number
}

type Thresholds = typeof swipe

/**
 * Decides what a released drag means, by its main direction. Downward and too short drags return null: the card springs back.
 */
export function resolveGesture({ dx, dy, vx, vy }: DragSample, t: Thresholds = swipe): Decision | null {
  if (Math.abs(dx) >= Math.abs(dy)) {
    const flick = Math.abs(vx) >= t.commitVelocityPxPerMs && Math.abs(dx) >= t.minFlickPx
    if (dx >= t.commitDistancePx || (flick && dx > 0)) return 'like'
    if (dx <= -t.commitDistancePx || (flick && dx < 0)) return 'dislike'
    return null
  }
  const flick = vy <= -t.commitVelocityPxPerMs && dy <= -t.minFlickPx
  return dy <= -t.commitDistancePx || flick ? 'watched' : null
}

/** Live feedback while dragging: which action is being approached and how close (0–1). */
export function dragIntent({ dx, dy }: Pick<DragSample, 'dx' | 'dy'>, t: Thresholds = swipe): { decision: Decision | null; strength: number } {
  if (Math.abs(dx) >= Math.abs(dy)) {
    if (dx === 0) return { decision: null, strength: 0 }
    return { decision: dx > 0 ? 'like' : 'dislike', strength: Math.min(1, Math.abs(dx) / t.commitDistancePx) }
  }
  if (dy < 0) return { decision: 'watched', strength: Math.min(1, -dy / t.commitDistancePx) }
  return { decision: null, strength: 0 }
}

/** Rotation follows horizontal travel, capped so the card never looks thrown. */
export function dragRotation(dx: number, t: Thresholds = swipe): number {
  const rotation = (dx / t.commitDistancePx) * (t.maxRotationDeg / 2)
  return Math.max(-t.maxRotationDeg, Math.min(t.maxRotationDeg, rotation))
}
