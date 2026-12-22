import { SearchX } from 'lucide-react'
import { PosterCard } from '@/entities/media/ui/PosterCard'
import { cn } from '@/shared/lib/cn'
import { Button } from '@/shared/ui/Button'
import { ErrorState } from '@/shared/ui/ErrorState'
import { Skeleton } from '@/shared/ui/Skeleton'
import type { useCatalogResults } from '../hooks/useCatalogResults'

const grid = 'grid grid-cols-2 gap-x-3.5 gap-y-7 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 2xl:grid-cols-6'

interface ResultsGridProps {
  results: ReturnType<typeof useCatalogResults>
  onReset?: () => void
  emptyTitle?: string
}

export function ResultsGrid({ results, onReset, emptyTitle = 'Bu seçimle bir şey bulamadık.' }: ResultsGridProps) {
  const { query, items, capped } = results

  if (query.isPending) {
    return (
      <div className={grid} aria-busy="true" aria-label="Sonuçlar yükleniyor">
        {Array.from({ length: 12 }, (_, i) => (
          <div key={i}>
            <Skeleton className="aspect-[2/3]" />
            <Skeleton className="mt-2.5 h-3.5 w-3/4" />
          </div>
        ))}
      </div>
    )
  }

  if (query.isError && items.length === 0) {
    return <ErrorState title="Sonuçlar şu an yüklenemedi." description="Bağlantını kontrol edip tekrar dene." onRetry={() => void query.refetch()} />
  }

  if (items.length === 0) {
    return (
      <div className="flex flex-col items-center rounded-card border border-dashed border-line-strong px-6 py-14 text-center">
        <SearchX aria-hidden className="size-7 text-fg-subtle" strokeWidth={1.5} />
        <p className="mt-5 font-display text-[1.36rem] leading-tight font-semibold text-fg">{emptyTitle}</p>
        <p className="mt-2 max-w-sm text-[14px] text-fg-muted">Birkaç filtreyi kaldırmayı ya da farklı bir tür denemeyi düşünebilirsin.</p>
        {onReset && (
          <Button variant="ghost" size="sm" className="mt-5" onClick={onReset}>
            Filtreleri temizle
          </Button>
        )}
      </div>
    )
  }

  return (
    <div>
      <ul
        className={cn(grid, 'transition-opacity duration-(--motion-base) ease-standard', query.isPlaceholderData && 'opacity-55')}
        aria-busy={query.isFetching}
      >
        {items.map((item) => (
          <li key={item.media.id} className="animate-fade-in">
            <PosterCard media={item.media} matchPercent={item.matchPercent} />
          </li>
        ))}
      </ul>

      <div className="mt-10 flex justify-center">
        {query.hasNextPage ? (
          <Button variant="secondary" className="border-line-strong bg-surface text-fg" disabled={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
            {query.isFetchingNextPage ? 'Yükleniyor…' : 'Daha fazla göster'}
          </Button>
        ) : capped ? (
          <p className="text-[13.5px] text-fg-muted">Daha fazlası için filtreleri biraz daralt.</p>
        ) : null}
      </div>
    </div>
  )
}
