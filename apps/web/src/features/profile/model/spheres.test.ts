import { describe, expect, it } from 'vitest'
import { packSpheres, SPHERES_WIDTH, sphereSizes } from './spheres'

describe('genre spheres', () => {
  it.each([[[0.4]], [[0.4, 0.3, 0.1]], [[0.3, 0.25, 0.2, 0.15, 0.1]], [[0.2, 0.2, 0.2, 0.2, 0.2, 0.2]]])('%j: none overlaps, none leaves the frame', (shares) => {
    const { spheres, height } = packSpheres(sphereSizes(shares))
    expect(spheres).toHaveLength(shares.length)
    spheres.forEach((a, i) => {
      expect(a.x - a.d / 2).toBeGreaterThanOrEqual(-0.01)
      expect(a.x + a.d / 2).toBeLessThanOrEqual(SPHERES_WIDTH + 0.01)
      expect(a.y - a.d / 2).toBeGreaterThanOrEqual(-0.01)
      expect(a.y + a.d / 2).toBeLessThanOrEqual(height + 0.01)
      for (const b of spheres.slice(i + 1)) expect(Math.hypot(a.x - b.x, a.y - b.y)).toBeGreaterThan((a.d + b.d) / 2)
    })
  })

  it('grows with the share, and stays readable when the share is tiny', () => {
    const [big = 0, half = 0, tiny = 0] = sphereSizes([0.4, 0.2, 0.001])
    expect(big).toBeGreaterThan(half)
    expect(half).toBeGreaterThan(tiny)
    expect(tiny).toBe(82)
  })
})
