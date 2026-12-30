import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'
import type { RecentEntry } from '../model/deck'
import { decisionLook } from '../model/look'

export function RecentEvaluations({ items }: { items: readonly RecentEntry[] }) {
  if (items.length === 0) return null
  return (
    <section aria-labelledby="swipe-recent">
      <h2 id="swipe-recent" className="text-[15px] font-medium text-fg">
        Son kaydırdıkların
      </h2>
      <ul className="mt-3.5 flex gap-2.5">
        {items.map(({ media, kind }) => {
          const { Icon, solid, done } = decisionLook[kind]
          return (
            <li key={media.id} className="relative animate-fade-in">
              <Link to={routes.media(media)} title={`${media.title} ${done}`} className="block rounded-lg transition-opacity duration-(--motion-fast) hover:opacity-85">
              <Artwork src={media.posterSmallUrl ?? media.backdropSmallUrl} alt={`${media.title} (${done})`} className="aspect-[0.85] w-[5.75rem] rounded-[14px] object-top" />
              <span className="absolute right-1.5 bottom-1.5 grid size-7 place-items-center rounded-full bg-media-scrim/70 text-media-fg backdrop-blur-md">
                <Icon aria-hidden className={cn('size-3.5', solid && 'fill-current')} strokeWidth={2.2} />
              </span>
              </Link>
            </li>
          )
        })}
      </ul>
    </section>
  )
}
