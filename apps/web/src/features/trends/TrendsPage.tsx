import { TrendingUp } from 'lucide-react'
import { useMemo, type CSSProperties } from 'react'
import { Link, useSearchParams } from 'react-router'
import { cn } from '@/shared/lib/cn'
import { routes } from '@/shared/config/routes'
import { useAmbientColor } from '@/shared/lib/useAmbientColor'
import { Button } from '@/shared/ui/Button'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ErrorState } from '@/shared/ui/ErrorState'
import { SegmentedControl } from '@/shared/ui/SegmentedControl'
import { Skeleton } from '@/shared/ui/Skeleton'
import { useTrends, type TrendsResult } from './hooks/useTrends'
import { headline, parseChoices, sourceLabel, splitFeatured, typeOptions, updatedAgo, windowOptions, withChoice, type TrendChoices } from './model/trends'
import { FeaturedTrends } from './ui/FeaturedTrends'
import { TrendRow } from './ui/TrendRow'

/**
 * Trends: the provider's (TMDB) day/week lists in their own order. CineMatch only adds the viewer's match % and
 * watchlist state; nothing here re-ranks by personal taste. Choices live in the URL.
 */
export function TrendsPage() {
  const [params, setParams] = useSearchParams()
  const choices = useMemo(() => parseChoices(params), [params])
  const trends = useTrends(choices)
  const { featured, rest } = splitFeatured(trends.items)
  const ambient = useAmbientColor(featured[0]?.media.backdropSmallUrl)
  const update = (patch: Partial<TrendChoices>) => setParams(withChoice(patch), { preventScrollReset: true })

  return (
    <div className="ambient-transition relative isolate" style={ambient ? ({ '--ambient': ambient } as CSSProperties) : undefined}>
      {/* Faint tint from the leading title's artwork, as on Home; never behind text contrast. */}
      <div
        aria-hidden
        className="pointer-events-none absolute inset-x-0 top-0 -z-10 h-[48rem] bg-[radial-gradient(55%_40%_at_70%_30%,color-mix(in_oklab,var(--ambient)_55%,transparent),transparent_72%)] opacity-60 light:opacity-25"
      />

      <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
        <header className="animate-rise-in">
          <p className="text-eyebrow font-medium text-fg-muted uppercase">
            {trends.source ? `${sourceLabel(trends.source)} verisi` : 'Trendler'}
            {trends.capturedAtUtc && <span className="normal-case tracking-normal"> · {updatedAgo(trends.capturedAtUtc)} güncellendi</span>}
          </p>
          <h1 className="mt-4 font-display text-display font-semibold text-fg">
            Trendler
            <em className="block font-medium text-emphasis">{headline(choices.window)}</em>
          </h1>
          <p className="mt-4 max-w-xl text-[16px] text-fg-muted">
            Sıralama TMDB’nin güncel trend listesinden gelir.{' '}
            {trends.signedIn ? 'Eşleşme yüzdesi yalnızca senin zevkine göre hesaplanır; sırayı değiştirmez.' : 'Giriş yaparsan her yapımın sana ne kadar uygun olduğunu da görürsün.'}
          </p>
        </header>

        <div className="mt-8 flex flex-wrap items-center gap-2.5">
          <SegmentedControl label="Dönem" value={choices.window} options={windowOptions} onChange={(window) => update({ window })} />
          <SegmentedControl label="İçerik" value={choices.type} options={typeOptions} onChange={(type) => update({ type })} />
        </div>

        <div className="mt-8">
          <TrendsContent trends={trends} choices={choices} featured={featured} rest={rest} />
        </div>
      </div>
    </div>
  )
}

function TrendsContent({ trends, choices, featured, rest }: {
  trends: TrendsResult
  choices: TrendChoices
  featured: ReturnType<typeof splitFeatured>['featured']
  rest: ReturnType<typeof splitFeatured>['rest']
}) {
  const { query, items, total, setInWatchlist } = trends

  if (query.isPending) return <TrendsSkeleton />

  if (query.isError && items.length === 0) {
    return <ErrorState title="Trendler şu an yüklenemedi." description="Bağlantını kontrol edip tekrar dene." onRetry={() => void query.refetch()} />
  }

  if (items.length === 0) return <TrendsEmpty />

  return (
    <div className={cn('transition-opacity duration-(--motion-base) ease-standard', query.isPlaceholderData && 'opacity-55')} aria-busy={query.isFetching}>
      <section aria-label="İlk üç">
        <FeaturedTrends items={featured} window={choices.window} onWatchlistChange={setInWatchlist} />
      </section>

      {rest.length > 0 && (
        <section aria-labelledby="trends-list" className="mt-12">
          <h2 id="trends-list" className="text-section font-semibold text-fg">Sıralamanın devamı</h2>
          <ol className="mt-4 grid grid-cols-1 gap-2.5 xl:grid-cols-2 xl:gap-x-3.5">
            {rest.map((item, i) => (
              <li
                key={item.media.id}
                className="animate-rise-in"
                // Only the first page staggers in; later pages simply fade up together.
                style={{ animationDelay: `calc(var(--motion-slow) * ${Math.min(i, 16) * 0.035})` }}
              >
                <TrendRow item={item} onWatchlistChange={setInWatchlist} />
              </li>
            ))}
          </ol>
        </section>
      )}

      <div className="mt-10 flex justify-center">
        {query.hasNextPage ? (
          <Button variant="secondary" className="border-line-strong bg-surface text-fg" disabled={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
            {query.isFetchingNextPage ? 'Yükleniyor…' : 'Daha fazla göster'}
          </Button>
        ) : (
          <p className="text-[13.5px] text-fg-subtle">Listenin tamamı: {total} yapım</p>
        )}
      </div>
    </div>
  )
}

function TrendsEmpty() {
  return (
    <div className="flex flex-col items-center rounded-card border border-dashed border-line-strong px-6 py-14 text-center">
      <TrendingUp aria-hidden className="size-7 text-fg-subtle" strokeWidth={1.5} />
      <p className="mt-5 font-display text-[1.7rem] leading-tight font-semibold text-fg">Trend listesi henüz hazır değil.</p>
      <p className="mt-2 max-w-sm text-[14px] text-fg-muted">Katalog TMDB’nin güncel listelerini aldığında burada görünecek. Bu arada popüler yapımlara göz atabilirsin.</p>
      <Link to={routes.discoverBy({ collection: 'trending' })} className={cn(buttonVariants({ variant: 'ghost', size: 'sm' }), 'mt-5')}>
        Popüler yapımları keşfet
      </Link>
    </div>
  )
}

/** Same geometry as the loaded page: featured spread + rows. */
function TrendsSkeleton() {
  return (
    <div aria-busy="true" aria-label="Trendler yükleniyor">
      <div className="grid grid-cols-2 gap-3 sm:gap-3.5 lg:grid-cols-[minmax(0,1.65fr)_minmax(0,1fr)] lg:grid-rows-2">
        <Skeleton className="col-span-2 aspect-[16/11] sm:aspect-[16/9] lg:col-span-1 lg:row-span-2 lg:aspect-auto lg:min-h-[31rem]" />
        <Skeleton className="aspect-[4/5] sm:aspect-[16/10] lg:aspect-auto lg:min-h-[15rem]" />
        <Skeleton className="aspect-[4/5] sm:aspect-[16/10] lg:aspect-auto lg:min-h-[15rem]" />
      </div>
      <Skeleton className="mt-12 h-6 w-48" />
      <div className="mt-4 grid grid-cols-1 gap-2.5 xl:grid-cols-2 xl:gap-x-3.5">
        {Array.from({ length: 6 }, (_, i) => (
          <Skeleton key={i} className="h-[5.1rem] sm:h-[6.75rem]" />
        ))}
      </div>
    </div>
  )
}
