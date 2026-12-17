import { Heart, ThumbsDown, ThumbsUp, type LucideIcon } from 'lucide-react'
import { formatMediaMeta } from '@/entities/media/format'
import type { MediaSummary } from '@/entities/media/model'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'
import type { Preference } from '../model/selection'

type Choice = Exclude<Preference, 'None'>

const choices: { value: Choice; label: string; Icon: LucideIcon; active: string }[] = [
  { value: 'Like', label: 'Beğendim', Icon: ThumbsUp, active: 'border-like/50 bg-like/15 text-[#86e3b4] light:text-like' },
  { value: 'Dislike', label: 'Beğenmedim', Icon: ThumbsDown, active: 'border-dislike/50 bg-dislike/15 text-[#f4a3a6] light:text-[#b42328]' },
  { value: 'Favorite', label: 'Favorim', Icon: Heart, active: 'border-cream/60 bg-cream/15 text-cream light:text-cream-fg' },
]

interface PreferenceRowProps {
  media: MediaSummary
  preference: Preference
  onChoose: (choice: Choice) => void
}

export function PreferenceRow({ media, preference, onChoose }: PreferenceRowProps) {
  return (
    <li className="flex flex-wrap items-center gap-x-4 gap-y-3 rounded-card border border-line bg-surface/60 p-3 sm:pr-4">
      <Artwork src={media.posterSmallUrl} alt="" className="aspect-[2/3] w-14 shrink-0 rounded-md" />
      <div className="min-w-0 flex-1">
        <p className="truncate text-[15px] font-semibold text-fg">{media.title}</p>
        <p className="mt-0.5 text-[13px] text-fg-muted">{formatMediaMeta(media)}</p>
      </div>
      <div role="group" aria-label={`${media.title} hakkında ne düşünüyorsun?`} className="flex w-full gap-1 sm:w-auto sm:gap-1.5">
        {choices.map(({ value, label, Icon, active }) => {
          const pressed = preference === value
          return (
            <button
              key={value}
              type="button"
              aria-pressed={pressed}
              onClick={() => onChoose(value)}
              className={cn(
                'inline-flex h-9 min-w-0 flex-1 items-center justify-center gap-1 rounded-full border px-2 text-[12px] font-medium sm:flex-none sm:gap-1.5 sm:px-3 sm:text-[13px]',
                'transition-[background-color,border-color,color,transform] duration-(--motion-fast) ease-standard active:scale-95',
                pressed ? active : 'border-line text-fg-muted hover:border-line-strong hover:text-fg',
              )}
            >
              <Icon aria-hidden className={cn('size-4 shrink-0', pressed && value !== 'Dislike' && 'fill-current')} />
              {label}
            </button>
          )
        })}
      </div>
    </li>
  )
}
