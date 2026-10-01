import { ListVideo } from 'lucide-react'
import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'
import type { ListSummary } from '../api/listsApi'
import { listMeta } from '../model/lists'

/** Cover: the list's first posters side by side, fading into the card; an empty list gets a quiet placeholder. */
export function ListCover({ posters, className }: { posters: readonly string[]; className?: string }) {
  if (posters.length === 0) {
    return (
      <div className={cn('grid place-items-center bg-[radial-gradient(120%_90%_at_30%_20%,var(--surface-raised),var(--surface))]', className)}>
        <ListVideo aria-hidden className="size-8 text-fg-subtle" strokeWidth={1.4} />
      </div>
    )
  }
  return (
    <div className={cn('grid grid-cols-4 gap-px bg-line', className)}>
      {Array.from({ length: 4 }, (_, i) => (
        <Artwork key={i} src={posters[i]} alt="" className="size-full object-cover" />
      ))}
    </div>
  )
}

/** One list on /lists: cover, serif name, two-line description, size and freshness. The whole card opens the list. */
export function ListCard({ list }: { list: ListSummary }) {
  return (
    <Link
      to={routes.list(list.id)}
      className="group flex h-full flex-col overflow-hidden rounded-card border border-line bg-surface/50 shadow-card transition-[border-color,box-shadow,background-color] duration-(--motion-base) ease-standard hover:border-line-strong hover:bg-surface hover:shadow-lift"
    >
      <div className="relative aspect-[2.2/1] overflow-hidden sm:aspect-[16/9]">
        <ListCover posters={list.previewPosters} className="absolute inset-0 transition-transform duration-(--motion-poster) ease-standard group-hover:scale-[1.03]" />
        {list.previewPosters.length > 0 && (
          <div aria-hidden className="absolute inset-0 bg-[linear-gradient(180deg,transparent_45%,rgb(8_9_11/0.55)_100%)]" />
        )}
      </div>
      <div className="flex flex-1 flex-col p-4">
        <h2 className="line-clamp-2 font-display text-[1.45rem] leading-tight font-semibold text-fg group-hover:text-emphasis">{list.name}</h2>
        {list.description && <p className="mt-1.5 line-clamp-2 text-[13.5px] text-fg-muted">{list.description}</p>}
        <p className="mt-auto pt-3 text-[12.5px] text-fg-subtle">{listMeta(list.itemCount, list.updatedAtUtc)}</p>
      </div>
    </Link>
  )
}
