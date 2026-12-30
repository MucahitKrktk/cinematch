/** Space the spheres are laid out in; the page scales it to whatever width it has. */
export const SPHERES_WIDTH = 360
const GAP = 5
const SMALLEST = 82
const LARGEST = SPHERES_WIDTH * 0.46

export interface Sphere {
  x: number
  y: number
  /** Diameter. */
  d: number
}

/** Diameters by weight: the area follows the share, and none is too small to read. */
export const sphereSizes = (shares: readonly number[]): number[] => {
  const most = Math.max(...shares, 0)
  return shares.map((s) => Math.max(SMALLEST, LARGEST * Math.sqrt(most <= 0 ? 1 : s / most)))
}

/**
 * The first in the middle; each next one touches one already there, in the free place nearest the middle. Places beside count
 * as nearer than places above and below, so the group stays wide and low. Never outside the width.
 */
export function packSpheres(diameters: readonly number[]): { spheres: Sphere[]; height: number } {
  const placed: { x: number; y: number; r: number }[] = []
  for (const d of diameters) {
    const r = d / 2
    let best = { x: 0, y: 0 }
    let bestCost = Infinity
    for (const at of placed) {
      for (let i = 0; i < 120; i++) {
        const angle = (i * Math.PI) / 60
        const x = at.x + Math.cos(angle) * (at.r + r + GAP)
        const y = at.y + Math.sin(angle) * (at.r + r + GAP)
        if (Math.abs(x) + r > SPHERES_WIDTH / 2) continue
        if (placed.some((p) => Math.hypot(p.x - x, p.y - y) < p.r + r + GAP - 0.01)) continue
        const cost = x * x * 0.5 + y * y * 1.5
        if (cost < bestCost) [best, bestCost] = [{ x, y }, cost]
      }
    }
    placed.push({ ...best, r })
  }
  const top = Math.min(...placed.map((p) => p.y - p.r))
  return {
    spheres: placed.map((p) => ({ x: p.x + SPHERES_WIDTH / 2, y: p.y - top, d: p.r * 2 })),
    height: Math.max(...placed.map((p) => p.y + p.r)) - top,
  }
}
