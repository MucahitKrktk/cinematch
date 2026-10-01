import { swipe } from '@/shared/motion/tokens'

export type Decision = 'like' | 'dislike' | 'skip'

export interface DragSample {
  dx: number
  dy: number
  /** Release velocity in px/ms (positive = right/down). */
  vx: number
  vy: number
}

type Thresholds = typeof swipe

/**
 * Decides what a released drag means. Horizontal intent wins when the drag is mostly sideways;
 * a downward drag never commits. Returns null to spring the card back.
 */
export function resolveGesture({ dx, dy, vx, vy }: DragSample, t: Thresholds = swipe): Decision | null {
  if (Math.abs(dx) >= Math.abs(dy)) {
    const flick = Math.abs(vx) >= t.commitVelocityPxPerMs && Math.abs(dx) >= t.minFlickPx
    if (dx >= t.commitDistancePx || (flick && dx > 0)) return 'like'
    if (dx <= -t.commitDistancePx || (flick && dx < 0)) return 'dislike'
    return null
  }
  const flickUp = vy <= -t.commitVelocityPxPerMs && dy <= -t.minFlickPx
  return dy <= -t.commitUpPx || flickUp ? 'skip' : null
}

/** Live feedback while dragging: which action is being approached and how close (0–1). */
export function dragIntent({ dx, dy }: Pick<DragSample, 'dx' | 'dy'>, t: Thresholds = swipe): { decision: Decision | null; strength: number } {
  if (Math.abs(dx) >= Math.abs(dy)) {
    if (dx === 0) return { decision: null, strength: 0 }
    return { decision: dx > 0 ? 'like' : 'dislike', strength: Math.min(1, Math.abs(dx) / t.commitDistancePx) }
  }
  return dy < 0 ? { decision: 'skip', strength: Math.min(1, -dy / t.commitUpPx) } : { decision: null, strength: 0 }
}

/** Rotation follows horizontal travel, capped so the card never looks thrown. */
export function dragRotation(dx: number, t: Thresholds = swipe): number {
  const rotation = (dx / t.commitDistancePx) * (t.maxRotationDeg / 2)
  return Math.max(-t.maxRotationDeg, Math.min(t.maxRotationDeg, rotation))
}
