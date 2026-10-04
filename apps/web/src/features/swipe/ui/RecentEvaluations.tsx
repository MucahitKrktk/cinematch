import { Heart, Plus, X } from 'lucide-react'
import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'
import type { RecentEntry } from '../model/deck'

const badge = {
  like: { Icon: Heart, className: 'border-like/60 bg-[#10251b] text-like [&_svg]:fill-current', label: 'ilgini çekti' },
  dislike: { Icon: X, className: 'border-dislike/60 bg-[#2a1112] text-dislike', label: 'ilgini çekmedi' },
  watchlist: { Icon: Plus, className: 'border-watchlist/60 bg-[#0f1b33] text-watchlist', label: 'izleme listene ekledin' },
}

export function RecentEvaluations({ items }: { items: readonly RecentEntry[] }) {
  if (items.length === 0) return null
  return (
    <section aria-labelledby="swipe-recent">
      <h2 id="swipe-recent" className="text-[15px] font-medium text-fg">
        Son Değerlendirdiklerin
      </h2>
      <ul className="mt-3.5 flex gap-2.5">
        {items.map(({ media, kind }) => {
          const { Icon, className, label } = badge[kind]
          return (
            <li key={media.id} className="relative animate-fade-in">
              <Link to={routes.movie(media.id)} title={`${media.title}: ${label}`} className="block rounded-lg transition-opacity duration-(--motion-fast) hover:opacity-85">
              <Artwork src={media.posterSmallUrl ?? media.backdropSmallUrl} alt={`${media.title} (${label})`} className="aspect-[0.85] w-[5.75rem] rounded-lg border border-line object-top" />
              <span className={cn('absolute right-1.5 bottom-1.5 grid size-7 place-items-center rounded-full border', className)}>
                <Icon aria-hidden className="size-3.5" strokeWidth={2.5} />
              </span>
              </Link>
            </li>
          )
        })}
      </ul>
    </section>
  )
}
