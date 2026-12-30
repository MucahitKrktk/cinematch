import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { buttonVariants } from '@/shared/ui/buttonVariants'

export function NotFoundPage() {
  return (
    <section className="px-(--gutter) pt-10 pb-24 sm:pt-16">
      <p className="text-eyebrow font-semibold text-fg-muted">404</p>
      <h1 className="mt-4 text-display font-bold">
        Bu sahne <em className="text-emphasis">kurguda kalmış.</em>
      </h1>
      <p className="mt-5 max-w-md text-[16px] text-fg-muted">Aradığın sayfa bulunamadı.</p>
      <Link to={routes.home} className={buttonVariants({ variant: 'primary', className: 'mt-8' })}>
        Ana sayfaya dön
      </Link>
    </section>
  )
}
