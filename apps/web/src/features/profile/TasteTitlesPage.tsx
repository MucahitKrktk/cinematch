import { Link } from 'react-router'
import { useLibrary } from '@/features/library/hooks/useLibrary'
import { titleGrid, TitleCard } from '@/features/library/ui/TitleCard'
import { routes } from '@/shared/config/routes'
import { Button } from '@/shared/ui/Button'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ErrorState } from '@/shared/ui/ErrorState'
import { Skeleton } from '@/shared/ui/Skeleton'

/** "Zevkini oluşturanlar": the titles answered with "Bana göre" and not seen yet. Taking one out stops it from shaping the picks. */
export function TasteTitlesPage() {
  const { query, queryKey, items } = useLibrary('taste', {})

  return (
    <div className="px-(--gutter) pt-4 pb-20 sm:pt-8">
      <h1 className="text-display font-bold text-fg">Zevkini oluşturanlar</h1>
      <p className="mt-3 max-w-xl text-[17px] leading-snug text-fg-muted">
        Kaydırırken “Bana göre” dediklerin. Önerilerin bunlara benzer; sana uymayanı çıkarabilirsin.
      </p>
      <div className="mt-8">
        {query.isPending ? (
          <Skeleton className="h-[15.5rem] rounded-[32px]" aria-busy="true" />
        ) : query.isError && items.length === 0 ? (
          <ErrorState title="Bu liste şu an yüklenemedi." onRetry={() => void query.refetch()} />
        ) : items.length === 0 ? (
          <div className="flex flex-col items-center rounded-[28px] bg-overlay-active px-6 py-14 text-center">
            <p className="text-[1.44rem] leading-tight font-semibold text-fg">Henüz “Bana göre” dediğin bir yapım yok.</p>
            <p className="mt-2 max-w-md text-[15px] text-fg-muted">Birkaç film kaydır; sağa attıkların burada birikir.</p>
            <Link to={routes.swipe} className={buttonVariants({ variant: 'primary', className: 'mt-6' })}>Kaydırmaya başla</Link>
          </div>
        ) : (
          <>
            <ul className={titleGrid}>
              {items.map((item) => <TitleCard key={item.media.id} item={item} view="taste" queryKey={queryKey} />)}
            </ul>
            {query.hasNextPage && (
              <div className="mt-8 flex justify-center">
                <Button variant="quiet" disabled={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
                  {query.isFetchingNextPage ? 'Yükleniyor…' : 'Daha fazla göster'}
                </Button>
              </div>
            )}
          </>
        )}
      </div>
    </div>
  )
}
