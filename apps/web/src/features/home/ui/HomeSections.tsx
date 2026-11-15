import { routes } from '@/shared/config/routes'
import { ScrollRow } from '@/shared/ui/ScrollRow'
import { SectionHeader, SectionLink } from '@/shared/ui/SectionHeader'
import { Skeleton } from '@/shared/ui/Skeleton'
import type { HomeFeed } from '../api/homeFeed'
import { toDiscoveryTiles } from '../model/discoveryTiles'
import { DiscoverTile } from './DiscoverTile'
import { RecommendationCard } from './RecommendationCard'
import { TrendingCard } from './TrendingCard'

/* Column sizing is shared by the real rows and their skeletons so loading never shifts layout. */
const recommendationColumns =
  'auto-cols-[78%] sm:auto-cols-[calc((100%-0.875rem)/2)] md:auto-cols-[calc((100%-1.75rem)/3)] lg:auto-cols-[calc((100%-2.625rem)/4)] xl:auto-cols-[calc((100%-3.5rem)/5)]'
const trendingColumns = 'auto-cols-[clamp(10.5rem,12.6vw,14rem)]'
const discoverGrid = 'grid grid-cols-2 gap-3.5 md:grid-cols-3 xl:grid-cols-6'

/** `personal`: a signed-in member. Guests get the same row as an honest "popular" shelf, without match badges. */
export function RecommendationsSection({ items, inWatchlist, personal }: { items: HomeFeed['recommendations']; inWatchlist: readonly string[]; personal: boolean }) {
  if (items.length === 0) return null
  return (
    <section aria-labelledby="home-recommendations">
      <SectionHeader id="home-recommendations" title={personal ? 'Sana Özel Öneriler' : 'Çok Sevilenler'} to={routes.discover} />
      <ScrollRow label={personal ? 'Sana özel öneriler' : 'Çok sevilenler'} className={recommendationColumns}>
        {items.map((item) => (
          <RecommendationCard key={item.media.id} item={item} inWatchlist={inWatchlist.includes(item.media.id)} personal={personal} />
        ))}
      </ScrollRow>
    </section>
  )
}

export function TrendingSection({ items }: { items: HomeFeed['trending'] }) {
  if (items.length === 0) return null
  return (
    <section aria-labelledby="home-trending">
      <SectionHeader
        id="home-trending"
        title="Bu Hafta Yükselenler"
        to={routes.trends}
        action={<SectionLink to={routes.trends}>Tümünü Gör</SectionLink>}
      />
      <ScrollRow label="Bu hafta yükselenler" className={trendingColumns}>
        {items.map((item) => (
          <TrendingCard key={item.media.id} item={item} />
        ))}
      </ScrollRow>
    </section>
  )
}

export function DiscoverSection({ collections }: { collections: HomeFeed['collections'] }) {
  const tiles = toDiscoveryTiles(collections)
  if (tiles.length === 0) return null
  return (
    <section aria-labelledby="home-discover">
      <SectionHeader id="home-discover" title="Keşfet" />
      <div className={discoverGrid}>
        {tiles.map((tile) => (
          <DiscoverTile key={tile.key} tile={tile} />
        ))}
      </div>
    </section>
  )
}

export function HomeSectionsSkeleton() {
  return (
    <div aria-busy="true" aria-label="Yükleniyor" className="space-y-10">
      <div>
        <Skeleton className="mb-4 h-6 w-52" />
        <div className={`grid grid-flow-col gap-3.5 overflow-hidden ${recommendationColumns}`}>
          {Array.from({ length: 5 }, (_, i) => (
            <Skeleton key={i} className="aspect-[1.18]" />
          ))}
        </div>
      </div>
      <div>
        <Skeleton className="mb-4 h-6 w-56" />
        <div className={`grid grid-flow-col gap-3.5 overflow-hidden ${trendingColumns}`}>
          {Array.from({ length: 8 }, (_, i) => (
            <Skeleton key={i} className="aspect-[1.37]" />
          ))}
        </div>
      </div>
      <div>
        <Skeleton className="mb-4 h-6 w-24" />
        <div className={discoverGrid}>
          {Array.from({ length: 6 }, (_, i) => (
            <Skeleton key={i} className="aspect-[2.1]" />
          ))}
        </div>
      </div>
    </div>
  )
}
