import { Check } from 'lucide-react'
import type { MediaSummary } from '@/entities/media/model'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'

interface PosterToggleProps {
  media: MediaSummary
  selected: boolean
  onToggle: () => void
}

export function PosterToggle({ media, selected, onToggle }: PosterToggleProps) {
  return (
    <button type="button" aria-pressed={selected} onClick={onToggle} className="group rounded-card text-left">
      <span
        className={cn(
          'relative block aspect-[2/3] overflow-hidden rounded-card border bg-surface',
          'transition-[border-color,box-shadow,transform] duration-(--motion-base) ease-standard group-active:scale-[0.98]',
          selected
            ? 'border-fg shadow-[0_0_0_1px_var(--color-solid),var(--shadow-lift)]'
            : 'border-line shadow-card group-hover:border-line-strong',
        )}
      >
        <Artwork
          src={media.posterSmallUrl}
          alt=""
          className="absolute inset-0 size-full transition-[opacity,transform] duration-(--motion-poster) ease-standard group-hover:scale-[1.03]"
        />
        <span
          aria-hidden
          className={cn(
            'absolute inset-0 transition-colors duration-(--motion-base) ease-standard',
            selected ? 'bg-media-scrim/40' : 'bg-transparent group-hover:bg-media-scrim/10',
          )}
        />
        <span
          aria-hidden
          className={cn(
            'absolute top-2.5 right-2.5 grid size-7 place-items-center rounded-full border backdrop-blur-md',
            'transition-[background-color,border-color,color,transform] duration-(--motion-fast) ease-standard',
            selected
              ? 'scale-100 border-transparent bg-solid text-on-solid'
              : 'scale-90 border-white/60 bg-media-scrim/40 text-transparent group-hover:scale-100',
          )}
        >
          <Check className="size-4" strokeWidth={2.5} />
        </span>
      </span>
      <span className="mt-2.5 block truncate text-[13.5px] font-medium text-fg">{media.title}</span>
      {media.year && <span className="block text-[12px] text-fg-subtle">{media.year}</span>}
    </button>
  )
}
