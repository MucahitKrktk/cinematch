import type { CSSProperties } from 'react'
import { useSession } from '@/features/auth/model/useSession'
import { useAmbientColor } from '@/shared/lib/useAmbientColor'
import { ErrorState } from '@/shared/ui/ErrorState'
import { useHomeFeed } from './api/useHomeFeed'
import { useRotatingIndex } from './hooks/useRotatingIndex'
import { GuestPromise } from './ui/GuestPromise'
import { HomeHero } from './ui/HomeHero'
import {
  DiscoverSection,
  HomeSectionsSkeleton,
  RecommendationsSection,
  TrendingSection,
} from './ui/HomeSections'

const HERO_ROTATION_MS = 9000

export function HomePage() {
  const { data, isPending, isError, refetch } = useHomeFeed()
  const personal = useSession().status === 'authenticated'
  const featured = data?.featured ?? []
  const rotation = useRotatingIndex(featured.length, HERO_ROTATION_MS)
  const ambient = useAmbientColor(featured[rotation.index]?.media.backdropSmallUrl)

  return (
    <div
      className="ambient-transition relative isolate"
      style={ambient ? ({ '--ambient': ambient } as CSSProperties) : undefined}
    >
      {/* Artwork-derived tint that continues the hero colour into the page, kept very quiet. */}
      <div
        aria-hidden
        className="pointer-events-none absolute inset-x-0 top-0 -z-10 h-[64rem] bg-[radial-gradient(60%_42%_at_62%_40%,color-mix(in_oklab,var(--ambient)_60%,transparent),transparent_72%)] opacity-70 light:opacity-25"
      />

      <HomeHero featured={featured} rotation={rotation} personal={personal} />

      <div className="space-y-10 px-(--gutter) pt-2 pb-16">
        {!personal && <GuestPromise />}
        {isPending ? (
          <HomeSectionsSkeleton />
        ) : isError ? (
          <ErrorState
            title="Öneriler şu an yüklenemedi."
            description="Bağlantını kontrol edip tekrar deneyebilirsin."
            onRetry={() => void refetch()}
          />
        ) : (
          <>
            <RecommendationsSection items={data.recommendations} inWatchlist={data.inWatchlist} personal={personal} />
            <TrendingSection items={data.trending} />
            <DiscoverSection collections={data.collections} />
          </>
        )}
      </div>
    </div>
  )
}
