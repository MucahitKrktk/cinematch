import { Ban, ChevronLeft, Flag } from 'lucide-react'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { initials } from '@/features/auth/model/initials'
import { ReportDialog } from '@/features/reviews/ui/ReportDialog'
import { ShareBars } from '@/features/profile/ui/ShareBars'
import { routes } from '@/shared/config/routes'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ErrorState } from '@/shared/ui/ErrorState'
import { Skeleton } from '@/shared/ui/Skeleton'
import type { PublicProfile } from './api/socialApi'
import { isNotFound, usePublicProfile } from './hooks/useSocial'
import { eraLabel, genreHref, publicStageCopy, typeLean } from './model/social'
import { BlockDialog } from './ui/BlockDialog'
import { FollowButton } from './ui/FollowButton'
import { UnblockButton } from './ui/UnblockButton'

/** A member's public profile: name, follow counts and the shareable part of their Film DNA. Nothing private. */
export function UserProfilePage() {
  const { userId = '' } = useParams()
  const query = usePublicProfile(userId)

  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <Link to={routes.following} className="inline-flex items-center gap-1 text-[13.5px] text-fg-muted hover:text-fg">
        <ChevronLeft aria-hidden className="size-4" /> Takip Ettiklerim
      </Link>
      {query.isPending ? (
        <ProfileSkeleton />
      ) : query.isError ? (
        <div className="mt-8">
          {isNotFound(query.error) ? (
            <div className="flex flex-col items-center rounded-card border border-dashed border-line-strong px-6 py-14 text-center">
              <p className="font-display text-[1.8rem] leading-tight font-semibold text-fg">Bu üye bulunamadı.</p>
              <Link to={routes.following} className={buttonVariants({ variant: 'ghost', size: 'sm', className: 'mt-5' })}>Takip Ettiklerime dön</Link>
            </div>
          ) : (
            <ErrorState title="Profil şu an yüklenemedi." description="Bağlantını kontrol edip tekrar dene." onRetry={() => void query.refetch()} />
          )}
        </div>
      ) : query.data.isBlocked ? (
        <div className="mt-8 flex flex-col items-center gap-5 rounded-card border border-dashed border-line-strong px-6 py-14 text-center">
          <div>
            <p className="font-display text-[1.8rem] leading-tight font-semibold break-words text-fg">{query.data.displayName}</p>
            <p className="mt-2 max-w-md text-[14.5px] text-fg-muted">Bu üyeyi engelledin. Birbirinizin yorumlarını ve listelerini göremezsiniz.</p>
          </div>
          <UnblockButton user={query.data} />
        </div>
      ) : (
        <Profile profile={query.data} />
      )}
    </div>
  )
}

function Profile({ profile }: { profile: PublicProfile }) {
  return (
    <>
      <header className="mt-6 flex animate-rise-in flex-col gap-6 sm:flex-row sm:items-end sm:justify-between">
        <div className="flex items-center gap-5 sm:gap-6">
          <span aria-hidden className="grid size-20 shrink-0 place-items-center rounded-full border border-line-strong bg-surface-raised font-display text-[2rem] font-semibold text-fg shadow-lift sm:size-24 sm:text-[2.4rem]">
            {initials(profile.displayName)}
          </span>
          <div className="min-w-0">
            <p className="text-eyebrow font-medium text-fg-muted uppercase">CineMatch üyesi</p>
            <h1 className="mt-2 font-display text-display font-semibold break-words text-fg">{profile.displayName}</h1>
            <p className="mt-2 text-[14px] text-fg-muted">
              <span className="font-display text-[1.3rem] font-semibold text-fg tabular-nums">{profile.followerCount}</span> takipçi
              <span aria-hidden> · </span>
              <span className="font-display text-[1.3rem] font-semibold text-fg tabular-nums">{profile.followingCount}</span> takip
            </p>
          </div>
        </div>
        {profile.isSelf ? (
          <Link to={routes.profile} className={buttonVariants({ variant: 'secondary', className: 'border-line-strong bg-surface text-fg' })}>
            Bu senin profilin — Film DNA’na git
          </Link>
        ) : (
          <div className="flex flex-col gap-2 sm:items-end">
            <FollowButton user={profile} variant="lead" />
            <SafetyActions profile={profile} />
          </div>
        )}
      </header>

      <section aria-labelledby="public-taste" className="mt-14 max-w-3xl">
        <p className="text-eyebrow font-medium text-fg-muted uppercase">Zevk özeti</p>
        {profile.taste ? (
          <>
            <h2 id="public-taste" className="mt-4 font-display text-[clamp(2rem,3.2vw,2.8rem)] leading-[1.02] font-semibold text-fg">
              {publicStageCopy[profile.taste.stage].lead} <em className="font-medium text-emphasis">{publicStageCopy[profile.taste.stage].emphasis}</em>
            </h2>
            {profile.taste.topGenres.length > 0 && (
              <div className="mt-8">
                <h3 className="mb-4 text-[13px] font-medium tracking-[0.12em] text-fg-subtle uppercase">Sevdiği türler</h3>
                <ShareBars
                  label="Sevdiği türler"
                  rows={profile.taste.topGenres.map((g) => ({ key: g.slug, label: g.name, share: g.share, href: genreHref(g.slug) }))}
                />
              </div>
            )}
            <ul className="mt-8 flex flex-wrap gap-2 text-[13.5px] text-fg-muted">
              {typeLean(profile.taste.types) && <li className="rounded-full border border-line px-3.5 py-1.5">{typeLean(profile.taste.types)}</li>}
              {eraLabel(profile.taste.favoriteEra) && <li className="rounded-full border border-line px-3.5 py-1.5">En çok {eraLabel(profile.taste.favoriteEra)} yapımları</li>}
            </ul>
            <p className="mt-6 text-[13px] text-fg-subtle">Türlere dokunarak Keşfet’te benzerlerini bulabilirsin.</p>
          </>
        ) : (
          <>
            <h2 id="public-taste" className="sr-only">Zevk özeti</h2>
            <p className="mt-4 rounded-card border border-dashed border-line-strong px-5 py-8 text-[14.5px] text-fg-muted">
              {profile.isSelf ? 'Zevk profilin henüz oluşuyor; birkaç yapımı değerlendirdikçe burada görünür.' : `${profile.displayName} için zevk özeti henüz oluşmadı.`}
            </p>
          </>
        )}
      </section>
    </>
  )
}

function SafetyActions({ profile }: { profile: PublicProfile }) {
  const [open, setOpen] = useState<'report' | 'block' | null>(null)
  const quiet = 'inline-flex items-center gap-1.5 rounded-full px-2.5 py-1.5 text-[13px] text-fg-muted hover:bg-overlay-hover hover:text-fg'
  return (
    <div className="flex justify-center gap-1">
      <button type="button" className={quiet} onClick={() => setOpen('report')}><Flag aria-hidden className="size-3.5" /> Bildir</button>
      <button type="button" className={quiet} onClick={() => setOpen('block')}><Ban aria-hidden className="size-3.5" /> Engelle</button>
      {open === 'report' && <ReportDialog open onClose={() => setOpen(null)} target={{ kind: 'member', userId: profile.id }} />}
      {open === 'block' && <BlockDialog user={profile} onClose={() => setOpen(null)} />}
    </div>
  )
}

function ProfileSkeleton() {
  return (
    <div className="mt-6" aria-busy="true" aria-label="Profil yükleniyor">
      <div className="flex items-center gap-5">
        <Skeleton className="size-20 rounded-full sm:size-24" />
        <div className="space-y-3"><Skeleton className="h-3 w-28" /><Skeleton className="h-12 w-64" /><Skeleton className="h-4 w-40" /></div>
      </div>
      <Skeleton className="mt-14 h-10 w-72" />
      <div className="mt-8 max-w-3xl space-y-3">{Array.from({ length: 5 }, (_, i) => <Skeleton key={i} className="h-5" />)}</div>
    </div>
  )
}
