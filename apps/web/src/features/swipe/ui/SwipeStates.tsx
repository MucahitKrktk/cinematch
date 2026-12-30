import { Clapperboard, RotateCw } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { Button } from '@/shared/ui/Button'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { Skeleton } from '@/shared/ui/Skeleton'

export function StackSkeleton() {
  return (
    <div className="relative aspect-(--card-ar) w-(--card-w)" aria-busy="true" aria-label="Filmler hazırlanıyor">
      <Skeleton className="absolute inset-0 rounded-[30px] opacity-50" style={{ transform: 'translateX(var(--fan-x)) translateY(6%) rotate(var(--fan-r)) scale(0.78)' }} />
      <Skeleton className="absolute inset-0 rounded-[30px] opacity-40" style={{ transform: 'translateX(calc(-0.95 * var(--fan-x))) translateY(4%) rotate(calc(-1.15 * var(--fan-r))) scale(0.82)' }} />
      <Skeleton className="absolute inset-0 rounded-[30px]" style={{ transform: 'rotate(var(--rest-rot))' }} />
    </div>
  )
}

/** Card-shaped surface for non-card states, so the layout never jumps. */
function StackPanel({ children }: { children: ReactNode }) {
  return (
    <div className="grid aspect-(--card-ar) w-(--card-w) animate-fade-in place-items-center rounded-[30px] bg-surface/60 p-8 shadow-[inset_0_0_0_1px_var(--glass-edge)] text-center backdrop-blur-md">
      <div className="flex flex-col items-center">{children}</div>
    </div>
  )
}

export function StackError({ onRetry }: { onRetry: () => void }) {
  return (
    <StackPanel>
      <p role="alert" className="font-display text-[1.52rem] leading-tight font-semibold text-fg">
        Filmler şu an <em className="text-emphasis">yüklenemedi.</em>
      </p>
      <p className="mt-3 text-[14px] text-fg-muted">Bağlantını kontrol edip tekrar dene.</p>
      <Button variant="quiet" size="sm" className="mt-6" onClick={onRetry}>
        <RotateCw aria-hidden /> Tekrar dene
      </Button>
    </StackPanel>
  )
}

export function StackEmpty() {
  return (
    <StackPanel>
      <Clapperboard aria-hidden className="size-8 text-fg-subtle" strokeWidth={1.5} />
      <p className="mt-6 font-display text-[1.52rem] leading-tight font-semibold text-fg">
        Şimdilik yeni film <em className="text-emphasis">kalmadı.</em>
      </p>
      <p className="mt-3 max-w-[17rem] text-[14px] text-fg-muted">Kataloğa yeni filmler eklendikçe burada seni bekliyor olacaklar.</p>
      <Link to={routes.home} className={buttonVariants({ variant: 'primary', size: 'sm', className: 'mt-6' })}>
        Ana sayfaya dön
      </Link>
    </StackPanel>
  )
}
