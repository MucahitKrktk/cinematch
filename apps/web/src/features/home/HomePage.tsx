import { useState } from 'react'
import { Link } from 'react-router'
import { moods } from '@/entities/mood/moods'
import { useSession } from '@/features/auth/model/useSession'
import { routes } from '@/shared/config/routes'
import { Ambient } from '@/shared/ui/Ambient'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ErrorState } from '@/shared/ui/ErrorState'
import type { MediaSummary } from '@/entities/media/model'
import { useHomeFeed } from './api/useHomeFeed'
import { GuestPromise } from './ui/GuestPromise'
import { HomeHero, HomeHeroSkeleton } from './ui/HomeHero'
import { DiscoverSection, HomeSectionsSkeleton, RecommendationRow, TrendingSection } from './ui/HomeSections'
import { TonightSection } from './ui/TonightSection'

export function HomePage() {
  const { data, isPending, isError, refetch } = useHomeFeed()
  const personal = useSession().status === 'authenticated'
  // The title on screen is held, so the feed refreshing after an action never swaps it away.
  const [held, setHeld] = useState<MediaSummary | null>(null)

  if (isPending) {
    return (
      <div aria-busy="true" aria-label="Yükleniyor">
        <HomeHeroSkeleton />
        <HomeSectionsSkeleton />
      </div>
    )
  }
  if (isError) {
    return (
      <div className="px-(--gutter) py-16">
        <ErrorState
          title="Öneriler şu an yüklenemedi."
          description="Bağlantını kontrol edip tekrar deneyebilirsin."
          onRetry={() => void refetch()}
        />
      </div>
    )
  }

  // An API from before the daily row still has tonight's picks to show.
  const today = data.today.length > 0 ? data.today : data.featured.map((p) => p.media)
  const shown = held && today.some((m) => m.id === held.id) ? held : today[0]

  return (
    <div className="relative isolate">
      <Ambient src={shown?.backdropSmallUrl} className="top-[calc(-1*var(--topbar-h))] h-[max(120rem,200vh)]" />
      {shown && <HomeHero items={today} media={shown} inWatchlist={data.inWatchlist.includes(shown.id)} onShow={setHeld} />}

      <div className="relative space-y-12 px-(--gutter) pb-16">
        <div className={shown ? 'relative -mt-36 lg:-mt-40' : 'pt-8'}>
          <RecommendationRow items={data.recommendations} inWatchlist={data.inWatchlist} personal={personal} />
        </div>
        {personal && <TonightSection picks={data.featured} inWatchlist={data.inWatchlist} />}
        <nav aria-label="Ruh haline göre bu akşam" className="scrollbar-none -mx-(--gutter) flex items-center gap-2 overflow-x-auto px-(--gutter)">
          <Link to={routes.tonight} className={buttonVariants({ variant: 'primary', size: 'sm', className: 'h-10 px-5' })}>
            Bana bir şey seç
          </Link>
          {moods.map((mood) => (
            <Link key={mood.key} to={routes.discoverBy({ mood: mood.key })} className={buttonVariants({ variant: 'quiet', size: 'sm', className: 'h-10 px-5' })}>
              {mood.label}
            </Link>
          ))}
        </nav>
        {!personal && <GuestPromise />}
        <TrendingSection items={data.trending} />
        <DiscoverSection collections={data.collections} />
      </div>
    </div>
  )
}
