import { ArrowLeft, ArrowRight, ArrowUp, Eye, RefreshCw, type LucideIcon } from 'lucide-react'
import { cn } from '@/shared/lib/cn'
import type { SwipeDecision } from '../model/deck'
import { decisionLook } from '../model/look'

const legend: { decision: SwipeDecision; Icon: LucideIcon; hint: string; detail: string }[] = [
  { decision: 'like', Icon: ArrowRight, hint: 'Sağa', detail: 'Bu tarzı seviyorsun. Benzerleri öne çıkar.' },
  { decision: 'watchlist', Icon: ArrowUp, hint: 'Yukarı', detail: 'Listene eklenir, izlemek için seni bekler.' },
  { decision: 'dislike', Icon: ArrowLeft, hint: 'Sola', detail: 'Bu yapım bir daha önerilmez. Türü önerilir.' },
  { decision: 'watched', Icon: Eye, hint: 'Köşedeki düğme', detail: 'Kütüphanene eklenir, sevdiysen kalp verirsin.' },
]

/** Right rail on wide screens: what each direction means, always in sight. */
export function SwipeGuide({ onRefresh, refreshing }: { onRefresh: () => void; refreshing: boolean }) {
  return (
    <aside className="relative z-40 hidden h-full flex-col justify-between gap-8 xl:flex" aria-label="Nasıl kullanılır">
      <ul className="flex flex-col gap-6">
        {legend.map(({ decision, Icon, hint, detail }) => (
          <li key={decision} className="flex gap-4">
            <span className="grid size-11 shrink-0 place-items-center rounded-full text-white" style={{ backgroundColor: decisionLook[decision].color }}>
              <Icon aria-hidden className="size-5" />
            </span>
            <span className="leading-snug">
              <span className="block text-[16px] font-semibold text-fg">
                <span className="sr-only">{hint}: </span>
                {decisionLook[decision].label}
              </span>
              <span className="mt-0.5 block text-[14px] text-fg-muted">{detail}</span>
            </span>
          </li>
        ))}
      </ul>

      <button
        type="button"
        onClick={onRefresh}
        disabled={refreshing}
        className="glass-piece inline-flex h-11 items-center gap-2.5 self-start rounded-full px-6 text-[14.5px] font-semibold text-fg transition-colors duration-(--motion-fast) hover:bg-white/20 disabled:opacity-60"
      >
        <RefreshCw aria-hidden className={cn('size-4', refreshing && 'animate-spin')} />
        Kartları yenile
      </button>
    </aside>
  )
}
