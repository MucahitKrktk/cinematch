import { useQuery } from '@tanstack/react-query'
import { Compass, Flame } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { PosterCard } from '@/entities/media/ui/PosterCard'
import { initials } from '@/features/auth/model/initials'
import { useViewerKey } from '@/features/auth/model/useSession'
import { routes } from '@/shared/config/routes'
import { Artwork } from '@/shared/ui/Artwork'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ErrorState } from '@/shared/ui/ErrorState'
import { Skeleton } from '@/shared/ui/Skeleton'
import { fetchProfile, profileKeys, type Profile } from './api/profileApi'
import { eraHref, eraLabels, runtimeHref, runtimeLabels, stageCopy, tasteSummary } from './model/taste'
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
        <Skeleton className="size-24 rounded-full" />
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
  const backdrop = taste.representative.find((m) => m.backdropSmallUrl)?.backdropSmallUrl
  const stats = [
    { n: counts.watched, label: 'izlenen', to: routes.watched },
    { n: counts.watchlist, label: 'izleme listesinde', to: routes.watchlist },
    { n: counts.favorites, label: 'favori', to: routes.favorites },
  ]

  return (
    <div>
      <section aria-labelledby="profile-name" className="relative isolate -mt-(--topbar-h) overflow-hidden px-(--gutter) pt-[calc(var(--topbar-h)+3rem)] pb-12">
        <div aria-hidden className="absolute inset-0 -z-10">
          {backdrop && <Artwork src={backdrop} alt="" className="size-full scale-105 object-[center_30%] opacity-30 blur-sm light:opacity-15" />}
          <div className="absolute inset-0 bg-[linear-gradient(90deg,var(--canvas)_10%,transparent_75%),linear-gradient(0deg,var(--canvas),transparent_60%)]" />
        </div>
        <div className="flex animate-rise-in flex-col gap-6 sm:flex-row sm:items-end">
          <span className="grid size-24 shrink-0 place-items-center rounded-full border border-line-strong bg-surface-raised font-display text-[2.4rem] font-semibold text-fg shadow-lift">
            {initials(profile.displayName)}
          </span>
          <div className="min-w-0">
            <p className="text-eyebrow font-medium text-fg-muted uppercase">Profil</p>
            <h1 id="profile-name" className="mt-3 font-display text-display font-semibold text-balance text-fg">{profile.displayName}</h1>
            <p className="mt-2 text-[14.5px] text-fg-muted">{memberSince.format(new Date(profile.memberSinceUtc))} tarihinden beri CineMatch’te</p>
            <p className="mt-4 flex flex-wrap gap-x-5 gap-y-1 text-[15px] text-fg-muted">
              {stats.map((s) => (
                <Link key={s.label} to={s.to} className="hover:text-fg">
                  <span className="font-display text-[1.4rem] font-semibold text-fg tabular-nums">{number.format(s.n)}</span> {s.label}
                </Link>
              ))}
            </p>
          </div>
        </div>
      </section>

      <FilmDna profile={profile} />
      <MyReviews />
    </div>
  )
}

function FilmDna({ profile }: { profile: Profile }) {
  const { taste } = profile
  const copy = stageCopy[taste.stage]
  const summary = tasteSummary(taste)

  return (
    <section aria-labelledby="film-dna" className="space-y-14 px-(--gutter) pt-4 pb-20">
      <header className="max-w-3xl animate-rise-in">
        <p className="text-eyebrow font-medium text-fg-muted uppercase">Film DNA</p>
        <h2 id="film-dna" className="mt-4 font-display text-[clamp(2.2rem,3.6vw,3.2rem)] leading-[1] font-semibold text-fg">
          {copy.lead} <em className="font-medium text-emphasis">{copy.emphasis}</em>
        </h2>
        <p className="mt-3 text-[14.5px] text-fg-muted">
          {taste.signalCount > 0
            ? `${number.format(taste.signalCount)} film tercihini anlamamıza yardımcı oldu.`
            : 'Henüz hiçbir tercih kaydetmedin.'}
        </p>
        <p className="mt-6 font-display text-[clamp(1.35rem,2vw,1.7rem)] leading-snug text-fg/90 italic">
          {summary ?? 'Biraz daha film değerlendirdikçe zevk profilin burada şekillenecek.'}
        </p>
        {taste.stage === 'Starting' && (
          <div className="mt-7 flex flex-wrap gap-2.5">
            <Link to={routes.swipe} className={buttonVariants({ variant: 'primary' })}><Flame aria-hidden /> Film Swipe ile başla</Link>
            <Link to={routes.discover} className={buttonVariants({ variant: 'secondary', className: 'border-line-strong bg-surface text-fg' })}><Compass aria-hidden /> Keşfet</Link>
          </div>
        )}
      </header>

      {taste.stage !== 'Starting' && (
        <div className="grid gap-x-16 gap-y-12 lg:grid-cols-2">
          {taste.topGenres.length > 0 && (
            <Dimension title="Öne çıkan türler" note="Beğenilerin güçlendirir, beğenmediklerin zayıflatır.">
              <ShareBars label="Tür dağılımı" rows={taste.topGenres.map((g) => ({ key: g.slug, label: g.name, share: g.share, href: `/discover?genre=${g.slug}` }))} />
              {taste.lessPreferred.length > 0 && (
                <p className="mt-5 text-[13px] text-fg-subtle">
                  Daha az yöneldiklerin:{' '}
                  {taste.lessPreferred.map((g, i) => (
                    <span key={g.slug}>{i > 0 && ', '}<span className="text-fg-muted">{g.name}</span></span>
                  ))}
                </p>
              )}
            </Dimension>
          )}
          {taste.eras && (
            <Dimension title="Dönemler">
              <ShareBars label="Dönem tercihi" rows={taste.eras.map((b) => ({ key: b.key, label: eraLabels[b.key] ?? b.key, share: b.share, href: eraHref(b) }))} />
            </Dimension>
          )}
          {taste.types && (
            <Dimension title="Film mi, dizi mi?">
              <div className="flex h-2 overflow-hidden rounded-full bg-line" role="img" aria-label={`Film %${Math.round(taste.types.movie * 100)}, dizi %${Math.round(taste.types.tvShow * 100)}`}>
                <span className="bg-cream" style={{ width: `${taste.types.movie * 100}%` }} />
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
