import { Clapperboard, RotateCw } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { Button } from '@/shared/ui/Button'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { Skeleton } from '@/shared/ui/Skeleton'
import { SESSION_SIZE } from '../model/deck'
import { ProgressRing } from './SessionProgress'

export function StackSkeleton() {
  return (
    <div className="relative aspect-[2/3] w-(--card-w)" aria-busy="true" aria-label="Filmler hazırlanıyor">
      <Skeleton className="absolute inset-0 rounded-[18px] opacity-50" style={{ transform: 'translateX(var(--fan-x)) translateY(6%) rotate(var(--fan-r)) scale(0.78)' }} />
      <Skeleton className="absolute inset-0 rounded-[18px] opacity-40" style={{ transform: 'translateX(calc(-0.95 * var(--fan-x))) translateY(4%) rotate(calc(-1.15 * var(--fan-r))) scale(0.82)' }} />
      <Skeleton className="absolute inset-0 rounded-[18px]" style={{ transform: 'rotate(var(--rest-rot))' }} />
    </div>
  )
}

/** Card-shaped surface for non-card states, so the layout never jumps. */
function StackPanel({ children }: { children: ReactNode }) {
  return (
    <div className="grid aspect-[2/3] w-(--card-w) animate-fade-in place-items-center rounded-[18px] border border-line bg-surface/60 p-8 text-center backdrop-blur-md">
      <div className="flex flex-col items-center">{children}</div>
    </div>
  )
}

export function StackError({ onRetry }: { onRetry: () => void }) {
  return (
    <StackPanel>
      <p role="alert" className="font-display text-[1.9rem] leading-tight font-semibold text-fg">
        Filmler şu an <em className="font-medium text-emphasis">yüklenemedi.</em>
      </p>
      <p className="mt-3 text-[14px] text-fg-muted">Bağlantını kontrol edip tekrar dene.</p>
      <Button variant="secondary" size="sm" className="mt-6 border-line-strong bg-surface text-fg" onClick={onRetry}>
        <RotateCw aria-hidden /> Tekrar dene
      </Button>
    </StackPanel>
  )
}

export function StackEmpty() {
  return (
    <StackPanel>
      <Clapperboard aria-hidden className="size-8 text-fg-subtle" strokeWidth={1.5} />
      <p className="mt-6 font-display text-[1.9rem] leading-tight font-semibold text-fg">
        Şimdilik yeni film <em className="font-medium text-emphasis">kalmadı.</em>
      </p>
      <p className="mt-3 max-w-[17rem] text-[14px] text-fg-muted">Kataloğa yeni filmler eklendikçe burada seni bekliyor olacaklar.</p>
      <Link to={routes.home} className={buttonVariants({ variant: 'primary', size: 'sm', className: 'mt-6' })}>
        Ana sayfaya dön
      </Link>
    </StackPanel>
  )
}

export function SessionComplete({ onContinue }: { onContinue: () => void }) {
  return (
    <StackPanel>
      <ProgressRing value={SESSION_SIZE} size={72} />
      <p role="status" className="mt-7 font-display text-[2rem] leading-[1.05] font-semibold text-balance text-fg">
        Zevkini <em className="font-medium text-emphasis">biraz daha iyi tanıyoruz.</em>
      </p>
      <p className="mt-3 max-w-[17rem] text-[14px] text-fg-muted">
        Bu turda {SESSION_SIZE} film değerlendirdin. Önerilerin buna göre güncellendi.
      </p>
      <div className="mt-7 flex flex-col items-center gap-2.5">
        <Button variant="primary" onClick={onContinue}>
          Keşfetmeye devam et
        </Button>
        <Link to={routes.home} className={buttonVariants({ variant: 'ghost', size: 'sm' })}>
          Ana sayfaya dön
        </Link>
      </div>
    </StackPanel>
  )
}
