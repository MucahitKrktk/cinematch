import { Check, Eye, FolderPlus, Heart, Plus, ThumbsUp, X } from 'lucide-react'
import { useState } from 'react'
import { promptSignIn, signInReasons } from '@/features/auth/model/signInPrompt'
import { AddToListDialog } from '@/features/lists/ui/AddToList'
import { cn } from '@/shared/lib/cn'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { Menu, type MenuItem } from '@/shared/ui/Menu'
import type { DetailInteractions } from '../hooks/useDetailInteractions'
import { TrailerButton } from './TrailerButton'

/**
 * Two places, two buttons: "Listeme ekle" (will watch) and "Kütüphaneme ekle" (has watched). A watched title is judged with the
 * heart; "Bana göre", "Bana göre değil" and the member's own lists wait in the "…" menu.
 */
export function DetailActions({ interactions, media }: { interactions: DetailInteractions; media: { id: string; title: string } }) {
  const { state: s, act, pending } = interactions
  const [picking, setPicking] = useState(false)
  const inWatchlist = Boolean(s?.inWatchlist)
  const watched = Boolean(s?.isWatched)
  const loved = watched && s?.reaction === 'Like'

  const items: MenuItem[] = [
    ...(watched ? [] : [{ label: 'Bana göre', Icon: ThumbsUp, checked: s?.reaction === 'Like', onSelect: () => act('like') }]),
    { label: 'Bana göre değil', Icon: X, checked: s?.reaction === 'Dislike', onSelect: () => act('dislike') },
    { label: 'Bir listeme koy', Icon: FolderPlus, onSelect: () => (s ? setPicking(true) : promptSignIn(signInReasons.list)) },
  ]

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap items-center gap-2.5">
        <button
          type="button"
          aria-pressed={s ? inWatchlist : undefined}
          aria-busy={pending.includes('watchlist') || undefined}
          onClick={() => act('watchlist')}
          className={cn(buttonVariants({ variant: inWatchlist || watched ? 'secondary' : 'primary', size: 'lg' }), 'max-sm:w-full')}
        >
          {inWatchlist ? <Check aria-hidden /> : <Plus aria-hidden />}
          {inWatchlist ? 'Listende' : 'Listeme ekle'}
        </button>
        <button
          type="button"
          aria-pressed={s ? watched : undefined}
          aria-busy={pending.includes('watched') || undefined}
          onClick={() => act('watched')}
          title="Daha önce izledim"
          className={cn(buttonVariants({ variant: 'secondary', size: 'lg' }), 'max-sm:flex-1')}
        >
          {watched ? <Check aria-hidden /> : <Eye aria-hidden />}
          {watched ? 'Kütüphanende' : 'Kütüphaneme ekle'}
        </button>
        {watched && (
          <button
            type="button"
            aria-pressed={loved}
            aria-label={`Sevdin mi? ${media.title}`}
            aria-busy={pending.includes('like') || undefined}
            onClick={() => act('like')}
            className={cn(buttonVariants({ variant: 'secondary', size: 'lg' }), 'animate-fade-in')}
          >
            <Heart aria-hidden className={cn(loved && 'fill-current')} />
            {loved ? 'Sevdin' : 'Sevdin mi?'}
          </button>
        )}
        <TrailerButton mediaId={media.id} title={media.title} className="h-13 px-6 text-[16px]" />
        <Menu label="Diğer işlemler" items={items} align="start" className="glass-piece size-13 text-media-fg hover:bg-white/20" />
      </div>

      {!s && <p className="text-[14px] text-media-muted">Listene eklemek ve zevkini kaydetmek için giriş yap.</p>}
      {interactions.failed && (
        <p role="alert" className="inline-flex w-fit animate-fade-in items-center gap-2 rounded-full bg-media-scrim/80 px-4 py-2 text-[13.5px] text-media-fg">
          İşlemin kaydedilemedi; önceki durum geri getirildi.
          <button type="button" onClick={interactions.dismissFailure} aria-label="Kapat" className="-mr-1.5 grid size-6 place-items-center rounded-full hover:bg-white/10">
            <X aria-hidden className="size-3.5" />
          </button>
        </p>
      )}
      <AddToListDialog open={picking} onClose={() => setPicking(false)} mediaId={media.id} title={media.title} />
    </div>
  )
}
