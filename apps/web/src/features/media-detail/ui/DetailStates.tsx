import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ErrorState } from '@/shared/ui/ErrorState'
import { Skeleton } from '@/shared/ui/Skeleton'

/** Same geometry as the loaded hero, so nothing jumps when data arrives. */
export function DetailSkeleton() {
  return (
    <div aria-busy="true" aria-label="Yükleniyor">
      <div className="relative -mt-(--topbar-h) flex min-h-[clamp(34rem,78vh,48rem)] items-end bg-[linear-gradient(0deg,var(--canvas),var(--surface))] px-(--gutter) pb-12">
        <div className="w-full max-w-3xl space-y-4">
          <Skeleton className="h-3 w-28" />
          <Skeleton className="h-16 w-3/4" />
          <Skeleton className="h-4 w-56" />
          <div className="flex gap-2 pt-2">
            <Skeleton className="h-11 w-52 rounded-full" />
            <Skeleton className="h-11 w-32 rounded-full" />
          </div>
        </div>
      </div>
      <div className="space-y-4 px-(--gutter) pt-6">
        <Skeleton className="h-6 w-24" />
        <Skeleton className="h-24 w-full max-w-3xl" />
      </div>
    </div>
  )
}

export function DetailNotFound() {
  return (
    <section className="px-(--gutter) pt-10 pb-24 sm:pt-16">
      <p className="text-eyebrow font-medium text-fg-muted uppercase">404</p>
      <h1 className="mt-4 font-display text-display font-semibold">
        Bu yapımı <em className="font-medium text-emphasis">bulamadık.</em>
      </h1>
      <p className="mt-5 max-w-md text-[16px] text-fg-muted">Bağlantı eski olabilir ya da yapım katalogdan kaldırılmış olabilir.</p>
      <Link to={routes.home} className={buttonVariants({ variant: 'primary', className: 'mt-8' })}>
        Ana sayfaya dön
      </Link>
    </section>
  )
}

export function DetailError({ onRetry }: { onRetry: () => void }) {
  return (
    <div className="px-(--gutter) pt-10">
      <ErrorState title="Bu sayfa şu an yüklenemedi." description="Bağlantını kontrol edip tekrar deneyebilirsin." onRetry={onRetry} />
    </div>
  )
}
