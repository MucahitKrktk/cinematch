import { useCallback, useEffect, useState } from 'react'
import { usePrefersReducedMotion } from '@/shared/motion/usePrefersReducedMotion'

/**
 * Auto-advancing index for the hero carousel. Pauses while the user hovers/focuses the hero,
 * when the tab is hidden, and entirely under prefers-reduced-motion. Manual selection restarts the timer.
 */
export function useRotatingIndex(count: number, intervalMs: number) {
  const reducedMotion = usePrefersReducedMotion()
  const [rawIndex, setRawIndex] = useState(0)
  const [paused, setPaused] = useState(false)
  const index = count > 0 ? rawIndex % count : 0

  useEffect(() => {
    if (count < 2 || paused || reducedMotion) return
    const id = window.setInterval(() => {
      if (document.visibilityState === 'visible') setRawIndex((i) => (i + 1) % count)
    }, intervalMs)
    return () => window.clearInterval(id)
  }, [count, paused, reducedMotion, intervalMs, index])

  const pause = useCallback(() => setPaused(true), [])
  const resume = useCallback(() => setPaused(false), [])

  return { index, select: setRawIndex, pause, resume }
}

export type Rotation = ReturnType<typeof useRotatingIndex>
