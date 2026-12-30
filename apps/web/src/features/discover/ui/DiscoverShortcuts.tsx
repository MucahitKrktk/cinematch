import { Gem, Sparkles, Star, Target, Timer, TrendingUp, type LucideIcon } from 'lucide-react'
import type { CollectionKey } from '@/features/catalog/model/filters'
import { cn } from '@/shared/lib/cn'

const shortcuts: { key: CollectionKey; label: string; Icon: LucideIcon; personal?: boolean }[] = [
  { key: 'trending', label: 'Bu hafta yükselenler', Icon: TrendingUp },
  { key: 'top-rated', label: 'Yüksek puanlılar', Icon: Star },
  { key: 'new', label: 'Yeni çıkanlar', Icon: Sparkles },
  { key: 'hidden-gems', label: 'Gizli cevherler', Icon: Gem },
  { key: 'short', label: '90 dakikadan kısa', Icon: Timer },
  { key: 'for-you', label: 'Sana en uygun', Icon: Target, personal: true },
]

/** Curated entry points; each maps to a real server-side preset. "Sana en uygun" only for signed-in users. */
export function DiscoverShortcuts({ active, signedIn, onSelect }: { active: CollectionKey | undefined; signedIn: boolean; onSelect: (key: CollectionKey | undefined) => void }) {
  return (
    <nav aria-label="Hızlı keşif" className="scrollbar-none -mx-(--gutter) flex gap-2.5 overflow-x-auto px-(--gutter) pb-1">
      {shortcuts
        .filter((s) => signedIn || !s.personal)
        .map(({ key, label, Icon }) => {
          const selected = active === key
          return (
            <button
              key={key}
              type="button"
              aria-pressed={selected}
              onClick={() => onSelect(selected ? undefined : key)}
              className={cn(
                'inline-flex h-10 shrink-0 items-center gap-2 rounded-full border px-4 text-[13.5px] whitespace-nowrap backdrop-blur-md',
                'transition-[background-color,border-color,color,transform] duration-(--motion-fast) ease-standard active:scale-[0.98]',
                selected ? 'border-transparent bg-solid text-on-solid' : 'border-line bg-overlay-active text-fg hover:border-line-strong',
              )}
            >
              <Icon aria-hidden className="size-4" />
              {label}
            </button>
          )
        })}
    </nav>
  )
}
