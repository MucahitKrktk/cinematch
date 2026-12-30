import { useQueries } from '@tanstack/react-query'
import { LayoutGrid } from 'lucide-react'
import { Link, useNavigate } from 'react-router'
import type { MediaSummary } from '@/entities/media/model'
import { useSession, useViewerKey } from '@/features/auth/model/useSession'
import { catalogKeys, fetchCatalogPage } from '@/features/catalog/api/catalogApi'
import { toApiQuery } from '@/features/catalog/model/filters'
import { routes } from '@/shared/config/routes'
import { Ambient } from '@/shared/ui/Ambient'
import { Artwork } from '@/shared/ui/Artwork'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { feelingHref, feelings } from '../model/feelings'
import { DiscoverShortcuts } from './DiscoverShortcuts'

/** Keşfet opens with one question; every answer is a strip of film from edge to edge. */
export function FeelingsPage() {
  const navigate = useNavigate()
  const viewer = useViewerKey()
  const signedIn = useSession().status === 'authenticated'
  const pages = useQueries({
    queries: feelings.map(({ filters }) => {
      const apiQuery = toApiQuery(filters, false, 12)
      return {
        queryKey: ['feeling', ...catalogKeys.page(apiQuery, viewer)],
        queryFn: ({ signal }: { signal: AbortSignal }) => fetchCatalogPage(apiQuery, 1, signal),
        staleTime: 10 * 60_000,
      }
    }),
  })

  // One still per feeling, no title twice.
  const used = new Set<string>()
  const stills = pages.map(({ data }): MediaSummary | undefined => {
    const media = data?.items.map((i) => i.media).find((m) => m.backdropUrl !== null && !used.has(m.id))
    if (media) used.add(media.id)
    return media
  })

  return (
    <div className="relative isolate pt-4 pb-20 sm:pt-8">
      <Ambient src={stills[0]?.backdropSmallUrl} className="top-[calc(-1*var(--topbar-h))]" />
      <h1 className="px-(--gutter) text-display font-bold text-fg">Canın ne çekiyor?</h1>

      <ul className="mt-7">
        {feelings.map((feeling, i) => (
          <li key={feeling.key}>
            <Link
              to={feelingHref(feeling)}
              data-theme="dark"
              className="group relative isolate flex h-[7.25rem] items-center overflow-hidden bg-media-scrim px-(--gutter) focus-visible:-outline-offset-4 sm:h-36 lg:h-44"
            >
              <Artwork
                key={stills[i]?.id}
                src={stills[i]?.backdropUrl}
                alt=""
                className="absolute inset-0 -z-10 size-full object-[center_28%] transition-[opacity,transform] duration-(--motion-poster) ease-standard group-hover:scale-[1.03]"
              />
              <span aria-hidden className="absolute inset-0 -z-10 bg-[linear-gradient(90deg,rgb(8_9_11/0.62)_0%,rgb(8_9_11/0.3)_45%,rgb(8_9_11/0.08)_100%)]" />
              <span className="text-[38px] leading-none font-bold tracking-[-0.035em] text-media-fg sm:text-[52px]">{feeling.name}</span>
            </Link>
          </li>
        ))}
      </ul>

      <div className="mt-8 px-(--gutter)">
        <DiscoverShortcuts active={undefined} signedIn={signedIn} onSelect={(collection) => collection && navigate(routes.discoverBy({ collection }))} />
        <Link to={`${routes.discover}?browse=all`} className={buttonVariants({ variant: 'primary', className: 'mt-5' })}>
          <LayoutGrid aria-hidden /> Tüm katalog
        </Link>
      </div>
    </div>
  )
}
