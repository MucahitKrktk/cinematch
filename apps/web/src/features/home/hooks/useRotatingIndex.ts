import { useCallback, useEffect, useState } from 'react'
import { usePrefersReducedMotion } from '@/shared/motion/usePrefersReducedMotion'

/**
 * Auto-advancing index for the hero carousel. Pauses while the user hovers/focuses the hero and when the tab is
 * hidden; stops for good once the user picks or swipes, and never runs under prefers-reduced-motion.
 */
export function useRotatingIndex(count: number, intervalMs: number) {
  const reducedMotion = usePrefersReducedMotion()
  const [rawIndex, setRawIndex] = useState(0)
  const [paused, setPaused] = useState(false)
  const [taken, setTaken] = useState(false)
  const index = count > 0 ? rawIndex % count : 0

  useEffect(() => {
    if (count < 2 || paused || taken || reducedMotion) return
    const id = window.setInterval(() => {
      if (document.visibilityState === 'visible') setRawIndex((i) => (i + 1) % count)
    }, intervalMs)
    return () => window.clearInterval(id)
  }, [count, paused, taken, reducedMotion, intervalMs, index])

  const pause = useCallback(() => setPaused(true), [])
  const resume = useCallback(() => setPaused(false), [])

  const select = useCallback((next: number) => {
    setTaken(true)
    setRawIndex(next)
  }, [])
  const step = useCallback((by: 1 | -1) => count > 1 && select((index + by + count) % count), [count, index, select])

  return { index, select, step, pause, resume }
}

export type Rotation = ReturnType<typeof useRotatingIndex>
