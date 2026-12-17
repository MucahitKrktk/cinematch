import { Check, Eye, Heart, Plus, ThumbsDown, ThumbsUp, X } from 'lucide-react'
import type { ReactNode } from 'react'
import { cn } from '@/shared/lib/cn'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import type { DetailInteractions } from '../hooks/useDetailInteractions'
import type { DetailControl } from '@/features/interactions/model/interactionState'
import { AddToListButton } from '@/features/lists/ui/AddToList'
import { TrailerButton } from './TrailerButton'

const iconButton =
  'grid size-11 place-items-center rounded-full border backdrop-blur-md transition-[background-color,border-color,color,transform] duration-(--motion-fast) ease-standard active:scale-95 disabled:opacity-60'
const idle = 'border-white/15 bg-media-scrim/55 text-media-fg hover:border-white/30 hover:bg-media-scrim/75'

function Toggle({ control, label, pressed, pressedClass, children, interactions }: {
  control: DetailControl
  label: string
  pressed: boolean
  pressedClass: string
  children: ReactNode
  interactions: DetailInteractions
}) {
  return (
    <button
      type="button"
      aria-pressed={interactions.state ? pressed : undefined}
      aria-label={label}
      title={label}
      aria-busy={interactions.pending.includes(control) || undefined}
      onClick={() => interactions.act(control)}
      className={cn(iconButton, pressed ? pressedClass : idle)}
    >
      {children}
    </button>
  )
}

/** İzledim · İzleme listesi · Favori · Beğendim / Beğenmedim through the shared interaction API; "Listeye ekle" opens the custom-list picker. */
export function DetailActions({ interactions, media }: { interactions: DetailInteractions; media: { id: string; title: string } }) {
  const s = interactions.state
  const inWatchlist = Boolean(s?.inWatchlist)
  const watched = Boolean(s?.isWatched)

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap items-center gap-2.5 sm:gap-3">
        <button
          type="button"
          aria-pressed={s ? inWatchlist : undefined}
          aria-busy={interactions.pending.includes('watchlist') || undefined}
          onClick={() => interactions.act('watchlist')}
          className={cn(buttonVariants({ variant: inWatchlist ? 'secondary' : 'primary' }), 'max-sm:w-full')}
        >
          {inWatchlist ? <Check aria-hidden /> : <Plus aria-hidden />}
          {inWatchlist ? 'İzleme Listemde' : 'İzleme Listesine Ekle'}
        </button>
        <button
          type="button"
          aria-pressed={s ? watched : undefined}
          aria-busy={interactions.pending.includes('watched') || undefined}
          onClick={() => interactions.act('watched')}
          className={cn(buttonVariants({ variant: 'secondary' }), watched && 'border-like/50 bg-like/15 text-[#86e3b4]', 'max-sm:flex-1')}
        >
          {watched ? <Check aria-hidden /> : <Eye aria-hidden />}
          İzledim
        </button>
        <TrailerButton mediaId={media.id} title={media.title} className="max-sm:flex-1" />

        <div className="flex gap-2 max-sm:w-full max-sm:justify-center" role="group" aria-label="Görüşün">
          <Toggle control="favorite" label={s?.isFavorite ? 'Favorilerden çıkar' : 'Favorilere ekle'} pressed={Boolean(s?.isFavorite)}
            pressedClass="border-cream/60 bg-cream/15 text-cream [&_svg]:fill-current" interactions={interactions}>
            <Heart aria-hidden className="size-[18px]" />
          </Toggle>
          <Toggle control="like" label="Beğendim" pressed={s?.reaction === 'Like'}
            pressedClass="border-like/55 bg-like/18 text-[#86e3b4] [&_svg]:fill-current" interactions={interactions}>
            <ThumbsUp aria-hidden className="size-[18px]" />
          </Toggle>
          <Toggle control="dislike" label="Beğenmedim" pressed={s?.reaction === 'Dislike'}
            pressedClass="border-dislike/55 bg-dislike/18 text-[#f4a3a6]" interactions={interactions}>
            <ThumbsDown aria-hidden className="size-[18px]" />
          </Toggle>
          <span aria-hidden className="mx-0.5 w-px self-stretch bg-white/15" />
          <AddToListButton mediaId={media.id} title={media.title} variant="hero" />
        </div>
      </div>

      {!s && <p className="text-[13px] text-media-muted">İzleme listene eklemek ve zevkini kaydetmek için giriş yap.</p>}
      {interactions.failed && (
        <p role="alert" className="inline-flex w-fit animate-fade-in items-center gap-2 rounded-full border border-dislike/30 bg-[#1d1011]/85 px-3.5 py-1.5 text-[12.5px] text-[#f4b1b3]">
          İşlemin kaydedilemedi; önceki durum geri getirildi.
          <button type="button" onClick={interactions.dismissFailure} aria-label="Kapat" className="-mr-1 grid size-5 place-items-center rounded-full hover:bg-white/10">
            <X aria-hidden className="size-3.5" />
          </button>
        </p>
      )}
    </div>
  )
}
