import { Clapperboard, Coffee, Heart, Hourglass, Infinity as InfinityIcon, Layers, Moon, Smile, Sparkles, Timer, Tv, Zap, type LucideIcon } from 'lucide-react'
import { useState, type CSSProperties, type ReactNode } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { moods, type MoodKey } from '@/entities/mood/moods'
import { useSession } from '@/features/auth/model/useSession'
import { useHomeFeed } from '@/features/home/api/useHomeFeed'
import { applyInteraction } from '@/features/interactions/api/interactionsApi'
import { routes } from '@/shared/config/routes'
import { useAmbientColor } from '@/shared/lib/useAmbientColor'
import { usePrefersReducedMotion } from '@/shared/motion/usePrefersReducedMotion'
import { ErrorState } from '@/shared/ui/ErrorState'
import { Skeleton } from '@/shared/ui/Skeleton'
import type { TonightPick } from './api/tonightApi'
import { useTonightDecision } from './hooks/useTonightDecision'
import {
  currentStep,
  isComplete,
  moodLabel,
  parseChoices,
  refine,
  steps,
  timeOptions,
  toSearchParams,
  typeLabel,
  typeOptions,
  without,
  type CompleteChoices,
  type TonightChoices,
  type TonightStep,
} from './model/choices'
import { arrangePicks } from './model/decision'
import { Alternatives } from './ui/Alternatives'
import { ChoicesBar } from './ui/ChoicesBar'
import { ChoiceStep, type ChoiceOption } from './ui/ChoiceStep'
import { DecisionEmpty, RerollsUsed } from './ui/DecisionEnd'
import { DecisionHero, RerollButton } from './ui/DecisionHero'
import { TonightBackdrop } from './ui/TonightBackdrop'

const moodIcons: Record<MoodKey, LucideIcon> = { calm: Coffee, thrilling: Zap, thoughtful: Sparkles, fun: Smile, romantic: Heart, dark: Moon }
const typeIcons = { movie: Clapperboard, tv: Tv, any: Layers } as const
const timeIcons = { short: Timer, medium: Hourglass, any: InfinityIcon } as const

/**
 * "Bu Akşam Ne İzlesem?": three quick choices → one decision (+ at most two alternatives).
 * The URL holds the choices; the server makes the decision.
 */
export function TonightPage() {
  const [params, setParams] = useSearchParams()
  const choices = parseChoices(params)
  const step = currentStep(choices)
  const complete = isComplete(choices) ? choices : null
  const decision = useTonightDecision(complete)
  const update = (next: TonightChoices) => setParams(toSearchParams(next))

  return complete ? (
    <DecisionView choices={complete} decision={decision} onChange={update} />
  ) : (
    <ChoiceFlow step={step ?? 'mood'} choices={choices} onChange={update} />
  )
}

function Stage({ children, backdrop, quiet, align = 'end', style }: {
  children: ReactNode
  backdrop: string | null | undefined
  quiet?: boolean
  align?: 'end' | 'center'
  style?: CSSProperties | undefined
}) {
  return (
    <section
      aria-labelledby="tonight-title"
      style={style}
      className={`ambient-transition relative isolate -mt-(--topbar-h) flex min-h-[max(36rem,100dvh)] flex-col px-(--gutter) pt-[calc(var(--topbar-h)+1rem)] pb-8 sm:pb-12 ${align === 'center' ? 'justify-end md:justify-center' : ''}`}
    >
      <TonightBackdrop src={backdrop} quiet={quiet ?? false} />
      {children}
    </section>
  )
}

function ChoiceFlow({ step, choices, onChange }: { step: TonightStep; choices: TonightChoices; onChange: (next: TonightChoices) => void }) {
  // Quiet, blurred artwork from the public home feed; decoration only — nothing is preselected from it.
  const feed = useHomeFeed()
  const backdrop = feed.data?.featured[0]?.media.backdropSmallUrl
  const previous = steps[steps.indexOf(step) - 1]
  const summary = [choices.mood && moodLabel(choices.mood), step === 'time' && choices.type && typeLabel(choices.type)].filter(Boolean).join(' · ')
  // The genre refinement lists the mood's own genres, so a new mood starts without it.
  const choose = (value: string) =>
    onChange({ ...(step === 'mood' && value !== choices.mood ? without(choices, 'genre') : choices), [step]: value })

  const content: { title: ReactNode; label: string; intro?: string; options: ChoiceOption[] } =
    step === 'mood'
      ? {
          title: <>Bu akşam nasıl bir <em className="font-medium text-media-emphasis">ruh halindesin?</em></>,
          label: 'Ruh hali',
          intro: 'Üç kısa seçim, tek bir güçlü öneri.',
          options: moods.map((m) => ({ value: m.key, label: m.label, Icon: moodIcons[m.key] })),
        }
      : step === 'type'
        ? {
            title: <>Film mi, <em className="font-medium text-media-emphasis">dizi mi?</em></>,
            label: 'Film veya dizi',
            options: typeOptions.map((o) => ({ ...o, Icon: typeIcons[o.value] })),
          }
        : {
            title: choices.type === 'tv'
              ? <>Bölümler ne kadar <em className="font-medium text-media-emphasis">uzun olsun?</em></>
              : <>Ne kadar <em className="font-medium text-media-emphasis">vaktin var?</em></>,
            label: 'Süre',
            options: timeOptions(choices.type ?? 'any').map((o) => ({ ...o, Icon: timeIcons[o.value] })),
          }

  return (
    <Stage backdrop={backdrop} quiet align="center">
      <div id="tonight-title" className="sr-only">{content.label}</div>
      <ChoiceStep
        key={step}
        step={step}
        title={content.title}
        {...(content.intro && { intro: content.intro })}
        {...(summary && { summary })}
        options={content.options}
        selected={choices[step]}
        onChoose={choose}
        {...(previous && { onBack: () => onChange(without(choices, previous)) })}
      />
    </Stage>
  )
}

function DecisionView({ choices, decision, onChange }: {
  choices: CompleteChoices
  decision: ReturnType<typeof useTonightDecision>
  onChange: (next: TonightChoices) => void
}) {
  const navigate = useNavigate()
  const session = useSession()
  const reduceMotion = usePrefersReducedMotion()
  const { data, isPending, isError, refetch, reroll, rerolling } = decision
  const [selected, setSelected] = useState<{ round: number; id: string } | null>(null)
  const picks = data ? arrangePicks(data, selected?.round === data.round ? selected.id : null) : []
  const [primary, ...alternatives] = picks
  const ambient = useAmbientColor(primary?.media.backdropSmallUrl)

  const accept = (pick: TonightPick) => {
    // An intent signal only (never like/watched); the page opens where the title can be watched.
    if (session.status === 'authenticated') void applyInteraction(pick.media.id, 'AcceptRecommendation', 'Tonight').catch(() => undefined)
    navigate(`${routes.movie(pick.media.id)}#detail-availability`)
  }

  if (isPending || isError) {
    return (
      <Stage backdrop={null} quiet>
        <div className="mt-auto max-w-2xl">
          {isError ? (
            <ErrorState title="Karar şu an verilemedi." description="Bağlantını kontrol edip tekrar deneyebilirsin." onRetry={() => void refetch()} />
          ) : (
            <div role="status" className="space-y-4">
              <p id="tonight-title" className="text-eyebrow font-medium text-media-muted uppercase">Senin için seçiyoruz…</p>
              <Skeleton className="h-16 w-4/5 max-w-lg bg-white/[0.06]" />
              <Skeleton className="h-4 w-2/3 max-w-sm bg-white/[0.06]" />
              <Skeleton className="h-12 w-full max-w-md rounded-full bg-white/[0.06]" />
            </div>
          )}
        </div>
      </Stage>
    )
  }

  if (!primary) {
    return (
      <Stage backdrop={null} quiet align="center">
        <DecisionEmpty choices={choices} exhausted={data.status === 'Exhausted'} />
      </Stage>
    )
  }

  return (
    <>
      <Stage backdrop={primary.media.backdropUrl ?? primary.media.posterUrl} style={ambient ? ({ '--ambient': ambient } as CSSProperties) : undefined}>
        <DecisionHero
          pick={primary}
          mood={choices.mood}
          busy={rerolling}
          onAccept={accept}
          header={
            <ChoicesBar
              choices={choices}
              moodGenres={data.moodGenres}
              onEdit={(key) => onChange(without(choices, key))}
              onRefine={(refinement) => onChange(refine(choices, refinement))}
            />
          }
          next={data.canReroll ? <RerollButton onClick={reroll} busy={rerolling} /> : <RerollsUsed choices={choices} />}
        />
      </Stage>
      <Alternatives
        picks={alternatives}
        onChoose={(pick) => {
          setSelected({ round: data.round, id: pick.media.id })
          window.scrollTo({ top: 0, behavior: reduceMotion ? 'auto' : 'smooth' })
        }}
      />
    </>
  )
}
