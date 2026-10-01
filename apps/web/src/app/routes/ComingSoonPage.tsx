import { ArrowLeft } from 'lucide-react'
import { Link, useMatches, useSearchParams } from 'react-router'
import { routes } from '@/shared/config/routes'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { routeTitle } from './routeHandle'

/** Placeholder for modules scheduled after Phase 1, so every navigation target resolves. */
export function ComingSoonPage() {
  const title = useMatches().map(routeTitle).filter(Boolean).at(-1) ?? 'Bu bölüm'
  const [params] = useSearchParams()
  const query = params.get('q')

  return (
    <section className="px-(--gutter) pt-10 pb-24 sm:pt-16">
      <p className="text-eyebrow font-medium text-fg-muted uppercase">Yakında</p>
      <h1 className="mt-4 font-display text-display font-semibold">{title}</h1>
      <p className="mt-5 max-w-md text-[16px] leading-relaxed text-fg-muted">
        {query ? (
          <>
            “<span className="text-fg">{query}</span>” araması, arama modülüyle birlikte gelecek.
          </>
        ) : (
          'Bu bölüm üzerinde çalışıyoruz. Şimdilik ana sayfadaki önerilerle başlayabilirsin.'
        )}
      </p>
      <Link to={routes.home} className={buttonVariants({ variant: 'ghost', size: 'sm', className: 'mt-8 -ml-3' })}>
        <ArrowLeft aria-hidden /> Ana sayfaya dön
      </Link>
    </section>
  )
}
