/**
 * Motion tokens for JS-driven animation. CSS counterparts live in shared/styles/index.css
 * (`--motion-*`, `--ease-*`); keep both in sync.
 */
export const duration = {
  instant: 90,
  fast: 160,
  base: 240,
  slow: 420,
  page: 380,
  poster: 640,
  crossfade: 1100,
} as const

export const easing = {
  standard: [0.2, 0, 0, 1],
  emphasized: [0.16, 1, 0.3, 1],
  exit: [0.4, 0, 1, 1],
} as const

/** Movie Swipe: distances/velocities that commit a card decision. */
export const swipe = {
  commitDistancePx: 120,
  /** Upward travel needed to skip (cards are taller than wide, so slightly less). */
  commitUpPx: 110,
  commitVelocityPxPerMs: 0.6,
  /** A fast flick still has to travel this far, so taps and jitters never commit. */
  minFlickPx: 28,
  maxRotationDeg: 8,
} as const

