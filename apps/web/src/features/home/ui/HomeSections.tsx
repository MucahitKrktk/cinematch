import { Link } from 'react-router'
import { StillCard } from '@/entities/media/ui/StillCard'
import { WatchlistToggle } from '@/features/library/ui/WatchlistToggle'
import { routes } from '@/shared/config/routes'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ScrollRow } from '@/shared/ui/ScrollRow'
import { SectionHeader } from '@/shared/ui/SectionHeader'
import { Skeleton } from '@/shared/ui/Skeleton'
import type { HomeFeed } from '../api/homeFeed'
import { toDiscoveryTiles } from '../model/discoveryTiles'
import { DiscoverTile } from './DiscoverTile'
import { TrendingCard } from './TrendingCard'

/* Column sizing is shared by the real rows and their skeletons so loading never shifts layout. */
const recommendationColumns =
  'auto-cols-[62%] sm:auto-cols-[calc((100%-0.875rem)/2.4)] md:auto-cols-[calc((100%-1.75rem)/3.3)] lg:auto-cols-[calc((100%-2.625rem)/4.3)] xl:auto-cols-[calc((100%-3.5rem)/5.3)]'
const trendingColumns = 'auto-cols-[clamp(10.5rem,12.6vw,14rem)]'
const discoverGrid = 'grid grid-cols-2 gap-3.5 md:grid-cols-3 xl:grid-cols-6'

/** More stills under tonight's title: the member's recommendations, or for a guest what many people love. */
export function RecommendationRow({ items, inWatchlist, personal }: { items: HomeFeed['recommendations']; inWatchlist: readonly string[]; personal: boolean }) {
  if (items.length === 0) return null
  return (
    <ScrollRow label={personal ? 'Sana özel öneriler' : 'Çok sevilenler'} className={recommendationColumns}>
      {items.map(({ media, matchPercent }) => (
        <StillCard
          key={media.id}
          media={media}
          matchPercent={personal ? matchPercent : undefined}
          action={<WatchlistToggle mediaId={media.id} title={media.title} inWatchlist={inWatchlist.includes(media.id)} />}
        />
      ))}
      <div role="listitem" className="grid snap-start place-items-center">
        <Link to={personal ? `${routes.discover}?sort=match` : `${routes.discover}?browse=all`} className={buttonVariants({ variant: 'quiet' })}>
          Hepsini gör
        </Link>
      </div>
    </ScrollRow>
  )
}

export function TrendingSection({ items }: { items: HomeFeed['trending'] }) {
  if (items.length === 0) return null
  return (
    <section aria-labelledby="home-trending">
      <SectionHeader
        id="home-trending"
        title="Bu hafta yükselenler"
        to={routes.trends}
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
    <div className="space-y-12 px-(--gutter) pb-16">
      <div className="relative -mt-36 lg:-mt-40">
        <div className={`grid grid-flow-col gap-3.5 overflow-hidden ${recommendationColumns}`}>
          {Array.from({ length: 5 }, (_, i) => (
            <Skeleton key={i} className="aspect-[1.28] rounded-[22px]" />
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
