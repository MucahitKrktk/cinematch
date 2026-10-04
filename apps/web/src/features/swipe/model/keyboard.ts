import type { SwipeDecision } from './deck'

export type SwipeCommand = SwipeDecision

/** ← ilgimi çekmedi · → ilgimi çekti · ↑ watchlist (the same command as the on-screen "+" button). There is no skip key and no "+" shortcut. */
export function keyToCommand(key: string): SwipeCommand | null {
  switch (key) {
    case 'ArrowLeft':
      return 'dislike'
    case 'ArrowRight':
      return 'like'
    case 'ArrowUp':
      return 'watchlist'
    default:
      return null
  }
}

/** Shortcuts must not hijack typing in the search box or any other field. */
export function isEditableTarget(target: EventTarget | null): boolean {
  if (typeof HTMLElement === 'undefined' || !(target instanceof HTMLElement)) return false
  return target.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT'].includes(target.tagName)
}
