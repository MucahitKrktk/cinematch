import { Eye, Heart, Plus, ThumbsDown, type LucideIcon } from 'lucide-react'
import type { SwipeDecision } from './deck'

/** How a decision looks and reads everywhere on this page. `outcome`: what letting go will do; `done` completes "<title> …" afterwards; `sign` marks what counts for or against. */
export const decisionLook: Record<SwipeDecision, { Icon: LucideIcon; label: string; sign?: '+' | '−'; outcome: string; done: string }> = {
  like: { Icon: Heart, label: 'Beğendim', sign: '+', outcome: 'Beğendiklerine eklenir, benzerleri öne çıkar', done: 'beğendiklerine eklendi' },
  dislike: { Icon: ThumbsDown, label: 'Beğenmedim', sign: '−', outcome: 'Bir daha önerilmez, türü önerilmeye devam eder', done: 'bir daha önerilmeyecek' },
  watched: { Icon: Eye, label: 'İzledim', outcome: 'İzlediklerine eklenir', done: 'izlediklerine eklendi' },
  watchlist: { Icon: Plus, label: 'Listeme ekle', outcome: 'İzleme listene eklenir', done: 'izleme listene eklendi' },
}
