import { ChevronRight, Heart, Minus, Plus, RefreshCw, WandSparkles, X, type LucideIcon } from 'lucide-react'
import { Link } from 'react-router'
import { useHomeFeed } from '@/features/home/api/useHomeFeed'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'

const legend: { Icon: LucideIcon; hint: string; label: string; tone: string }[] = [
  { Icon: Heart, hint: '→ Sağa kaydır', label: 'Beğen', tone: 'border-like/60 text-like [&_svg]:fill-current' },
  { Icon: X, hint: '← Sola kaydır', label: 'Beğenme', tone: 'border-dislike/60 text-dislike' },
  { Icon: Minus, hint: '↑ Yukarı kaydır', label: 'İzlemedim / Geç', tone: 'border-emphasis/60 text-emphasis' },
  { Icon: Plus, hint: '+ Tuşu', label: 'Listeme ekle', tone: 'border-line-strong text-fg' },
]

/** Right rail of the reference: editorial quote, gesture legend, refresh and today's pick. */
export function SwipeGuide({ onRefresh, refreshing }: { onRefresh: () => void; refreshing: boolean }) {
  const pick = useHomeFeed().data?.featured[0]?.media

  return (
    <aside className="relative z-40 hidden h-full flex-col justify-between gap-8 xl:flex" aria-label="Swipe rehberi">
      <div>
        <blockquote className="max-w-[15rem] font-display text-[1.4rem] leading-[1.3] text-fg-muted italic">
          “Bazen doğru film, doğru zamanda hayatını değiştirir.”
        </blockquote>
        <span aria-hidden className="mt-6 block h-px w-9 bg-line-strong" />
      </div>

      <ul className="flex flex-col gap-5">
        {legend.map(({ Icon, hint, label, tone }) => (
          <li key={label} className="flex items-center gap-4">
            <span className={cn('grid size-11 shrink-0 place-items-center rounded-full border bg-surface/40 backdrop-blur-md', tone)}>
              <Icon aria-hidden className="size-5" strokeWidth={2.25} />
            </span>
            <span className="leading-tight">
              <span className="block text-[13px] text-fg-muted">{hint}</span>
              <span className="mt-1 block text-[15px] text-fg">{label}</span>
            </span>
          </li>
        ))}
      </ul>

      <div className="flex flex-col items-start gap-4">
        <button
          type="button"
          onClick={onRefresh}
          disabled={refreshing}
          className="inline-flex h-12 items-center gap-3 rounded-full border border-line bg-surface/70 px-6 text-[14.5px] font-medium text-fg backdrop-blur-md transition-colors duration-(--motion-fast) hover:border-line-strong hover:bg-surface disabled:opacity-60"
        >
          <RefreshCw aria-hidden className={cn('size-4', refreshing && 'animate-spin')} />
          Önerilerimi Yenile
        </button>
        {pick && (
          <Link
            to={routes.movie(pick.id)}
            className="group flex w-full items-center gap-3.5 rounded-card border border-line bg-surface/60 p-4 backdrop-blur-md transition-colors duration-(--motion-fast) hover:border-line-strong"
          >
            <span className="grid size-10 shrink-0 place-items-center rounded-full bg-cream/12 text-cream">
              <WandSparkles aria-hidden className="size-[18px]" />
            </span>
            <span className="min-w-0 flex-1">
              <span className="block text-[15px] font-semibold text-fg">Bugünün Önerisi</span>
              <span className="block truncate text-[12.5px] text-fg-muted">Senin için özel seçildi · {pick.title}</span>
            </span>
            <ChevronRight aria-hidden className="size-4 text-fg-muted transition-transform duration-(--motion-fast) group-hover:translate-x-0.5" />
          </Link>
        )}
      </div>
    </aside>
  )
}
