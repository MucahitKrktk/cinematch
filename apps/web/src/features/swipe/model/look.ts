import { Bookmark, Eye, ThumbsUp, X, type LucideIcon } from 'lucide-react'
import type { SwipeDecision } from './deck'

/** How a decision looks and reads everywhere on this page. `color` is the verdict's own, as on any deck of cards: green yes, red no, blue for later; `done` completes "<title> …" afterwards. */
export const decisionLook: Record<SwipeDecision, { Icon: LucideIcon; solid?: boolean; color: string; label: string; done: string }> = {
  like: { Icon: ThumbsUp, solid: true, color: '#14a35a', label: 'Bana göre', done: 'zevkine işlendi' },
  dislike: { Icon: X, color: '#f23f4c', label: 'Bana göre değil', done: 'bir daha önerilmeyecek' },
  watchlist: { Icon: Bookmark, solid: true, color: '#2f7cf6', label: 'Sonra izle', done: 'listene eklendi' },
  watched: { Icon: Eye, color: '#2a2b30', label: 'Zaten izledim', done: 'kütüphanene eklendi' },
}
