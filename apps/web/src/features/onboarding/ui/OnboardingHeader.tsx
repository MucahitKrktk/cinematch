import { Logo } from '@/shared/ui/Logo'
import { Button } from '@/shared/ui/Button'
import { cn } from '@/shared/lib/cn'

interface OnboardingHeaderProps {
  step: 1 | 2
  onSkip: () => void
  skipping: boolean
}

export function OnboardingHeader({ step, onSkip, skipping }: OnboardingHeaderProps) {
  return (
    <header className="sticky top-0 z-20 border-b border-line bg-canvas/80 backdrop-blur-xl">
      <div className="mx-auto flex h-(--topbar-h) max-w-[92rem] items-center justify-between gap-4 px-(--gutter)">
        <Logo withTagline={false} />
        <div className="flex items-center gap-1.5" aria-label={`Adım ${step} / 2`} role="img">
          {[1, 2].map((i) => (
            <span
              key={i}
              className={cn(
                'block h-[3px] rounded-full transition-[width,background-color] duration-(--motion-slow) ease-emphasized',
                i === step ? 'w-9 bg-cream' : i < step ? 'w-5 bg-fg-muted' : 'w-5 bg-line-strong',
              )}
            />
          ))}
        </div>
        <Button variant="ghost" size="sm" onClick={onSkip} disabled={skipping}>
          Şimdilik atla
        </Button>
      </div>
    </header>
  )
}
