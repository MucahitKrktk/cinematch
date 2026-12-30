import { useQuery } from '@tanstack/react-query'
import { Compass } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { PosterCard } from '@/entities/media/ui/PosterCard'
import { StillCard } from '@/entities/media/ui/StillCard'
import { useViewerKey } from '@/features/auth/model/useSession'
import { useLibrary } from '@/features/library/hooks/useLibrary'
import { routes } from '@/shared/config/routes'
import { SwipeIcon } from '@/shared/ui/SwipeIcon'
import { Ambient } from '@/shared/ui/Ambient'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ErrorState } from '@/shared/ui/ErrorState'
import { ScrollRow } from '@/shared/ui/ScrollRow'
import { SectionHeader } from '@/shared/ui/SectionHeader'
import { Skeleton } from '@/shared/ui/Skeleton'
import { fetchProfile, profileKeys, type Profile, type Taste } from './api/profileApi'
import { eraHref, eraLabels, runtimeHref, runtimeLabels, tasteSummary } from './model/taste'
import { GenreSpheres } from './ui/GenreSpheres'
import { MyReviews } from './ui/MyReviews'
import { ShareBars } from './ui/ShareBars'

const memberSince = new Intl.DateTimeFormat('tr-TR', { month: 'long', year: 'numeric' })
const number = new Intl.NumberFormat('tr-TR')

export function ProfilePage() {
  const viewer = useViewerKey()
  const query = useQuery({ queryKey: profileKeys.me(viewer), queryFn: ({ signal }) => fetchProfile(signal) })

  if (query.isPending) {
    return (
      <div className="space-y-6 px-(--gutter) pt-10" aria-busy="true">
        <Skeleton className="size-44 rounded-full" />
        <Skeleton className="h-14 w-72" />
        <Skeleton className="h-40 w-full max-w-3xl" />
      </div>
    )
  }
  if (query.isError) return <div className="px-(--gutter) pt-10"><ErrorState title="Profilin şu an yüklenemedi." onRetry={() => void query.refetch()} /></div>
  return <ProfileView profile={query.data} />
}

function ProfileView({ profile }: { profile: Profile }) {
  const { taste, counts } = profile
  const summary = tasteSummary(taste)
  const portrait = taste.stage !== 'Starting' && taste.topGenres.length > 0
  const stats = [
    { n: counts.watchlist, label: 'listende', to: routes.watchlist },
    { n: counts.watched, label: 'izledin', to: routes.watched },
    { n: counts.loved, label: 'sevdin', to: routes.loved },
  ]

  return (
    <div className="relative isolate">
      <Ambient src={taste.representative.find((m) => m.backdropSmallUrl)?.backdropSmallUrl} className="top-[calc(-1*var(--topbar-h))]" />
      <section aria-labelledby="profile-name" className="grid animate-rise-in items-center gap-x-16 gap-y-8 px-(--gutter) pt-4 pb-14 lg:grid-cols-[minmax(0,1fr)_minmax(0,32rem)] lg:pt-10">
        {portrait && (
          <div className="mx-auto w-full max-w-[30rem] lg:order-2 lg:max-w-none">
            <GenreSpheres genres={taste.topGenres} stills={taste.representative} />
          </div>
        )}
        <div className="min-w-0">
          <h1 id="profile-name" className="text-display font-bold break-words text-fg">{profile.displayName}</h1>
          <p className="mt-4 max-w-xl text-[18px] leading-snug text-fg sm:text-[20px]">
            {summary ?? 'Birkaç yapım kaydır; zevkinin portresi burada belirsin.'}
          </p>
          <p className="mt-3 text-[14.5px] text-fg-muted">{memberSince.format(new Date(profile.memberSinceUtc))} tarihinden beri CineMatch’te</p>
          <p className="mt-4 flex flex-wrap gap-x-6 gap-y-1 text-[16px] text-fg-muted">
            {stats.map((s) => (
              <Link key={s.label} to={s.to} className="py-1 hover:text-fg">
                <span className="text-[19px] font-bold text-fg tabular-nums">{number.format(s.n)}</span> {s.label}
              </Link>
            ))}
          </p>
          {taste.stage === 'Starting' && (
            <div className="mt-6 flex flex-wrap gap-2.5">
              <Link to={routes.swipe} className={buttonVariants({ variant: 'primary' })}><SwipeIcon aria-hidden /> Kaydırmaya başla</Link>
              <Link to={routes.discover} className={buttonVariants({ variant: 'quiet' })}><Compass aria-hidden /> Keşfet</Link>
            </div>
          )}
          {taste.lessPreferred.length > 0 && (
            <p className="mt-5 text-[14.5px] text-fg-muted">
              Daha az yöneldiklerin: {taste.lessPreferred.map((g) => g.name.toLocaleLowerCase('tr')).join(', ')}.
            </p>
          )}
        </div>
      </section>

      <TasteTitlesRow />
      <TasteDetails taste={taste} />
      <MyReviews />
    </div>
  )
}

/** "Zevkini oluşturanlar": what was swiped right and not seen yet; the page behind the title lets each one be taken back. */
function TasteTitlesRow() {
  const { query, items } = useLibrary('taste', {})
  const total = query.data?.pages[0]?.totalCount ?? 0
  if (items.length === 0) return null
  return (
    <section aria-labelledby="taste-titles" className="animate-rise-in px-(--gutter) pb-14">
      <SectionHeader id="taste-titles" title="Zevkini oluşturanlar" to={routes.taste} />
      <p className="-mt-3 mb-4 text-[15px] text-fg-muted">“Bana göre” dediğin {number.format(total)} yapım.</p>
      <ScrollRow label="Zevkini oluşturanlar" className="auto-cols-[62%] sm:auto-cols-[calc((100%-1.75rem)/3)] lg:auto-cols-[calc((100%-3.5rem)/5)]">
        {items.slice(0, 12).map(({ media }) => <StillCard key={media.id} media={media} />)}
      </ScrollRow>
    </section>
  )
}

function TasteDetails({ taste }: { taste: Taste }) {
  if (taste.stage === 'Starting' && taste.representative.length === 0) return null
  return (
    <section aria-label="Zevkinin ayrıntıları" className="space-y-14 px-(--gutter) pb-16">
      {taste.stage !== 'Starting' && (
        <div className="grid gap-x-16 gap-y-12 lg:grid-cols-2">
          {taste.eras && (
            <Dimension title="Dönemler">
              <ShareBars label="Dönem tercihi" rows={taste.eras.map((b) => ({ key: b.key, label: eraLabels[b.key] ?? b.key, share: b.share, href: eraHref(b) }))} />
            </Dimension>
          )}
          {taste.types && (
            <Dimension title="Film mi, dizi mi?">
              <div className="flex h-2 overflow-hidden rounded-full bg-line" role="img" aria-label={`Film %${Math.round(taste.types.movie * 100)}, dizi %${Math.round(taste.types.tvShow * 100)}`}>
                <span className="bg-solid" style={{ width: `${taste.types.movie * 100}%` }} />
                <span className="bg-emphasis/50" style={{ width: `${taste.types.tvShow * 100}%` }} />
              </div>
              <p className="mt-3 flex justify-between text-[14px]">
                <Link to="/discover?type=movie" className="text-fg hover:text-emphasis">Film <span className="text-fg-muted">%{Math.round(taste.types.movie * 100)}</span></Link>
                <Link to="/discover?type=tv" className="text-fg hover:text-emphasis">Dizi <span className="text-fg-muted">%{Math.round(taste.types.tvShow * 100)}</span></Link>
              </p>
            </Dimension>
          )}
          {taste.runtimes && (
            <Dimension title="Film süresi">
              <ShareBars label="Süre tercihi" rows={taste.runtimes.map((b) => ({ key: b.key, label: runtimeLabels[b.key] ?? b.key, share: b.share, href: runtimeHref(b) }))} />
            </Dimension>
          )}
          {taste.ratings && (
            <Dimension title="Puanlama eğilimin">
              <p className="text-[15px] text-fg">
                {taste.ratings.ratedCount} puanında ortalaman <span className="font-semibold">{taste.ratings.averageRating.toFixed(1)}</span>
                {taste.ratings.averageCommunityRating !== null && (
                  <span className="text-fg-muted"> · aynı yapımların topluluk ortalaması {taste.ratings.averageCommunityRating.toFixed(1)}</span>
                )}
              </p>
            </Dimension>
          )}
        </div>
      )}

      {taste.representative.length > 0 && (
        <Dimension title="Seni anlatan yapımlar">
          <ul className="grid grid-cols-3 gap-x-3 gap-y-6 sm:grid-cols-4 lg:grid-cols-6">
            {taste.representative.map((media) => <li key={media.id}><PosterCard media={media} /></li>)}
          </ul>
        </Dimension>
      )}
    </section>
  )
}

function Dimension({ title, note, children }: { title: string; note?: string; children: ReactNode }) {
  return (
    <section className="animate-rise-in">
      <h3 className="text-section font-semibold text-fg">{title}</h3>
      {note && <p className="mt-1 text-[13px] text-fg-subtle">{note}</p>}
      <div className="mt-5">{children}</div>
    </section>
  )
}
