import { Compass, Layers, RotateCcw } from 'lucide-react'
import { Link } from 'react-router'
import { emptyFilters, toSearchParams as toDiscoverParams } from '@/features/catalog/model/filters'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import type { CompleteChoices } from '../model/choices'

const discoverFor = (choices: CompleteChoices) =>
  `${routes.discover}?${toDiscoverParams({ ...emptyFilters, mood: choices.mood, type: choices.type === 'any' ? 'all' : choices.type })}`

/** Where to go once the decision session is used up: change the choices, sharpen the taste, or browse. */
export function OtherPaths({ choices, primary = false }: { choices: CompleteChoices; primary?: boolean }) {
  return (
    <div className="flex flex-wrap gap-2.5">
      <Link to={routes.tonight} className={buttonVariants({ variant: primary ? 'primary' : 'secondary', size: primary ? 'md' : 'sm' })}>
        <RotateCcw aria-hidden /> Seçimleri Değiştir
      </Link>
      <Link to={routes.swipe} className={buttonVariants({ variant: 'secondary', size: primary ? 'md' : 'sm' })}>
        <Layers aria-hidden /> Film Swipe
      </Link>
      <Link to={discoverFor(choices)} className={buttonVariants({ variant: 'secondary', size: primary ? 'md' : 'sm' })}>
        <Compass aria-hidden /> Keşfet
      </Link>
    </div>
  )
}

/** Shown under the decision when no reroll is left. */
export function RerollsUsed({ choices }: { choices: CompleteChoices }) {
  return (
    <div className="space-y-3">
      <p className="text-[13.5px] text-media-muted">Bu akşam için en güçlü seçenekler bunlardı. Başka bir yoldan devam edebilirsin:</p>
      <OtherPaths choices={choices} />
    </div>
  )
}

/** No decision at all: every fitting title was shown, or nothing fits even after every fallback. */
export function DecisionEmpty({ choices, exhausted, className }: { choices: CompleteChoices; exhausted: boolean; className?: string }) {
  return (
    <div className={cn('max-w-2xl animate-rise-in', className)}>
      <p className="text-eyebrow font-medium text-media-muted uppercase">Bu akşam</p>
      <h1 id="tonight-title" className="mt-4 font-display text-display font-semibold text-balance text-media-fg">
        {exhausted ? 'Uygun seçenekleri' : 'Bu seçimlere uyan bir şey'}
        <br />
        <em className="font-medium text-media-emphasis">{exhausted ? 'birlikte gezdik.' : 'bulamadık.'}</em>
      </h1>
      <p className="mt-4 max-w-md text-[16px] leading-snug text-media-muted">
        Seçimlerini değiştirebilir, Film Swipe ile zevkini keskinleştirebilir ya da Keşfet’te kendin göz atabilirsin.
      </p>
      <div className="mt-7">
        <OtherPaths choices={choices} primary />
      </div>
    </div>
  )
}
