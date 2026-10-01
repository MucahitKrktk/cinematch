import type { SwipeDecision } from './deck'

export type SwipeCommand = SwipeDecision

/** ← dislike · → like · ↑ skip · + watchlist (both "+" layouts and the numpad). */
export function keyToCommand(key: string): SwipeCommand | null {
  switch (key) {
    case 'ArrowLeft':
      return 'dislike'
    case 'ArrowRight':
      return 'like'
    case 'ArrowUp':
      return 'skip'
    case '+':
    case '=':
    case 'Add':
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
