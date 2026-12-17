import type { CSSProperties, ReactNode } from 'react'
import { Link } from 'react-router'
import { useHomeFeed } from '@/features/home/api/useHomeFeed'
import { routes } from '@/shared/config/routes'
import { useAmbientColor } from '@/shared/lib/useAmbientColor'
import { Artwork } from '@/shared/ui/Artwork'
import { Logo } from '@/shared/ui/Logo'

interface AuthLayoutProps {
  eyebrow: string
  title: ReactNode
  description: string
  children: ReactNode
}

/**
 * Editorial split layout: tonight's featured artwork on one side, a quiet form column on the other.
 * Artwork comes from the public home feed, so no extra endpoint or hard-coded image is needed.
 */
export function AuthLayout({ eyebrow, title, description, children }: AuthLayoutProps) {
  const { data } = useHomeFeed()
  const featured = data?.featured[0]?.media
  const ambient = useAmbientColor(featured?.backdropSmallUrl)

  return (
    <div
      className="ambient-transition relative isolate min-h-dvh lg:grid lg:grid-cols-[minmax(0,1.1fr)_minmax(28rem,0.9fr)]"
      style={ambient ? ({ '--ambient': ambient } as CSSProperties) : undefined}
    >
      <aside className="relative isolate flex h-[34vh] min-h-56 flex-col justify-between overflow-hidden bg-media-scrim p-(--gutter) lg:sticky lg:top-0 lg:h-dvh">
        <div aria-hidden className="film-grain absolute inset-0 -z-10">
          <Artwork src={featured?.backdropUrl} alt="" loading="eager" fetchPriority="high" className="size-full object-[center_30%]" />
          <div className="absolute inset-0 bg-[linear-gradient(90deg,rgb(8_9_11/0.75)_0%,rgb(8_9_11/0.25)_55%,rgb(8_9_11/0.55)_100%)]" />
          <div className="absolute inset-x-0 bottom-0 h-2/3 bg-[linear-gradient(0deg,rgb(8_9_11/0.95),transparent)]" />
        </div>

        <Link to={routes.home} aria-label="CineMatch ana sayfa" className="self-start rounded-md">
          <Logo onMedia />
        </Link>

        <div className="hidden lg:block">
          <p className="font-display text-[clamp(2.25rem,3.2vw,3.25rem)] leading-[1.02] font-semibold text-media-fg">
            İyi filmler
            <br />
            <em className="font-medium text-media-emphasis">doğru insanları bulur.</em>
          </p>
          {featured && <p className="mt-4 text-[13px] text-media-muted">{featured.title}</p>}
        </div>
      </aside>

      <main className="relative flex items-center px-(--gutter) py-10 sm:py-14">
        <div
          aria-hidden
          className="pointer-events-none absolute inset-0 -z-10 bg-[radial-gradient(70%_50%_at_20%_10%,color-mix(in_oklab,var(--ambient)_45%,transparent),transparent_70%)] opacity-60 light:opacity-25"
        />
        <div className="mx-auto w-full max-w-[25rem] animate-page-in">
          <p className="text-eyebrow font-medium text-fg-muted uppercase">{eyebrow}</p>
          <h1 className="mt-4 font-display text-balance text-[clamp(2.25rem,3vw,2.9rem)] leading-[1.02] font-semibold text-fg">{title}</h1>
          <p className="mt-4 text-[15px] leading-relaxed text-fg-muted">{description}</p>
          <div className="mt-9">{children}</div>
        </div>
      </main>
    </div>
  )
}
