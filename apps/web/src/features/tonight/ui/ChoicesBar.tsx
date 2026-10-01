import { SlidersHorizontal } from 'lucide-react'
import { useId, useState } from 'react'
import { eraLabels } from '@/features/profile/model/taste'
import { cn } from '@/shared/lib/cn'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { eraKeys, moodLabel, timeLabel, typeLabel, type CompleteChoices, type Refinement, type TonightChoices } from '../model/choices'

interface ChoicesBarProps {
  choices: CompleteChoices
  moodGenres: readonly { slug: string; name: string }[]
  onEdit: (key: keyof TonightChoices) => void
  onRefine: (refinement: Refinement) => void
}

const pill = (active: boolean) =>
  cn(
    'h-9 rounded-full border px-3.5 text-[13px] transition-[background-color,border-color,color] duration-(--motion-fast) ease-standard',
    active ? 'border-cream bg-cream text-cream-fg' : 'border-white/12 bg-white/[0.06] text-media-fg hover:border-white/25 hover:bg-white/[0.12]',
  )

/** The answers stay visible and editable; the optional refinement (genre, era) never blocks a decision. */
export function ChoicesBar({ choices, moodGenres, onEdit, onRefine }: ChoicesBarProps) {
  const [open, setOpen] = useState(false)
  const panelId = useId()
  const refinements = [moodGenres.find((g) => g.slug === choices.genre)?.name, choices.era && eraLabels[choices.era]].filter(Boolean)
  const chip = buttonVariants({ variant: 'chip', size: 'sm', className: 'px-3.5' })

  const refine = (refinement: Refinement) => {
    setOpen(false)
    onRefine(refinement)
  }

  return (
    <div className="animate-fade-in">
      <div className="flex flex-wrap items-center gap-2" role="group" aria-label="Seçimlerin">
        <button type="button" className={chip} onClick={() => onEdit('mood')} aria-label={`Ruh hali: ${moodLabel(choices.mood)}. Değiştir`}>
          {moodLabel(choices.mood)}
        </button>
        <button type="button" className={chip} onClick={() => onEdit('type')} aria-label={`Tür: ${typeLabel(choices.type)}. Değiştir`}>
          {typeLabel(choices.type)}
        </button>
        <button type="button" className={chip} onClick={() => onEdit('time')} aria-label={`Süre: ${timeLabel(choices.type, choices.time)}. Değiştir`}>
          {timeLabel(choices.type, choices.time)}
        </button>
        <button
          type="button"
          aria-expanded={open}
          aria-controls={panelId}
          onClick={() => setOpen((v) => !v)}
          className={cn(chip, refinements.length > 0 && 'border-cream/50 bg-cream/12')}
        >
          <SlidersHorizontal aria-hidden />
          {refinements.length > 0 ? refinements.join(' · ') : 'İnce ayar'}
        </button>
      </div>

      {open && (
        <div
          id={panelId}
          className="mt-3 max-w-xl animate-rise-in space-y-4 rounded-[16px] border border-white/12 bg-media-scrim/75 p-4 backdrop-blur-xl"
        >
          <p className="text-[13px] text-media-muted">İsteğe bağlı — istersen biraz daha daralt.</p>
          <fieldset>
            <legend className="mb-2 text-[11.5px] font-medium tracking-[0.14em] text-media-muted uppercase">Tür</legend>
            <div className="flex flex-wrap gap-2">
              <button type="button" aria-pressed={!choices.genre} className={pill(!choices.genre)} onClick={() => refine({ genre: undefined, era: choices.era })}>
                Hepsi
              </button>
              {moodGenres.map((g) => (
                <button key={g.slug} type="button" aria-pressed={choices.genre === g.slug} className={pill(choices.genre === g.slug)}
                  onClick={() => refine({ genre: g.slug, era: choices.era })}>
                  {g.name}
                </button>
              ))}
            </div>
          </fieldset>
          <fieldset>
            <legend className="mb-2 text-[11.5px] font-medium tracking-[0.14em] text-media-muted uppercase">Dönem</legend>
            <div className="flex flex-wrap gap-2">
              <button type="button" aria-pressed={!choices.era} className={pill(!choices.era)} onClick={() => refine({ genre: choices.genre, era: undefined })}>
                Hepsi
              </button>
              {eraKeys.map((key) => (
                <button key={key} type="button" aria-pressed={choices.era === key} className={pill(choices.era === key)}
                  onClick={() => refine({ genre: choices.genre, era: key })}>
                  {eraLabels[key]}
                </button>
              ))}
            </div>
          </fieldset>
        </div>
      )}
    </div>
  )
}
