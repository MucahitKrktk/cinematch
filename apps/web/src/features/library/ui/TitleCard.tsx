import { useQueryClient, type InfiniteData } from '@tanstack/react-query'
import { Eye, FolderPlus, Heart, Trash2 } from 'lucide-react'
import { useCallback, useState } from 'react'
import { Link } from 'react-router'
import { formatMediaMeta } from '@/entities/media/format'
import type { InteractionState } from '@/features/interactions/api/interactionsApi'
import { useMediaInteractions } from '@/features/interactions/hooks/useMediaInteractions'
import type { DetailControl } from '@/features/interactions/model/interactionState'
import { AddToListDialog } from '@/features/lists/ui/AddToList'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'
import { Menu, type MenuItem } from '@/shared/ui/Menu'
import type { LibraryItem, LibraryPage } from '../api/libraryApi'
import { addedLabel, belongsToView, type TitleView } from '../model/libraryParams'

interface TitleCardProps {
  item: LibraryItem
  view: TitleView
  queryKey: readonly unknown[]
}

/** What takes a title out of each view. */
const leaving: Record<TitleView, { control: DetailControl; label: string; gone: string }> = {
  watchlist: { control: 'watchlist', label: 'Listemden çıkar', gone: 'listenden çıkarıldı.' },
  watched: { control: 'watched', label: 'Kütüphanemden çıkar', gone: 'kütüphanenden çıkarıldı.' },
  loved: { control: 'like', label: 'Kalbi kaldır', gone: 'sevdiklerinden çıkarıldı.' },
  taste: { control: 'like', label: 'Zevkimden çıkar', gone: 'zevkinden çıkarıldı.' },
}

/** One title of Filmlerim: its still with the name at the top. On a phone the cards overlap like cards in a wallet. */
export function TitleCard({ item, view, queryKey }: TitleCardProps) {
  const queryClient = useQueryClient()
  const { media } = item
  const [picking, setPicking] = useState(false)

  const onServerState = useCallback(
    (result: InteractionState) =>
      queryClient.setQueryData<InfiniteData<LibraryPage>>(queryKey, (data) =>
        data && {
          ...data,
          pages: data.pages.map((page) => ({
            ...page,
            items: page.items.map((i) => (i.media.id === media.id ? { ...i, state: result } : i)),
          })),
        },
      ),
    [queryClient, queryKey, media.id],
  )

  const { act, failed, ...interactions } = useMediaInteractions({ mediaId: media.id, serverState: item.state, source: 'Library', onServerState })
  const state = interactions.state ?? item.state
  const { control, label, gone } = leaving[view]

  if (!belongsToView(view, state)) {
    // "İzledim" moved it: undoing takes it out of the library and puts it back on the list.
    const moved = view === 'watchlist' && state.isWatched
    const undo = () => {
      act(moved ? 'watched' : control)
      if (moved) act('watchlist')
    }
    return (
      <li className="relative flex min-h-16 animate-fade-in items-center justify-between gap-3 self-start rounded-[22px] bg-overlay-active py-2 pr-2 pl-5 text-[14.5px] text-fg-muted max-md:mb-2.5">
        <span className="min-w-0 truncate">
          <span className="font-semibold text-fg">{media.title}</span> {moved ? 'kütüphanene eklendi.' : gone}
        </span>
        <button type="button" onClick={undo} className="h-11 shrink-0 rounded-full px-4 font-semibold text-fg hover:bg-overlay-hover">
          Geri al
        </button>
      </li>
    )
  }

  const added = addedLabel(item.addedAtUtc)
  const items: MenuItem[] = [
    ...(view === 'watchlist' || view === 'taste' ? [{ label: 'İzledim, kütüphaneme ekle', Icon: Eye, onSelect: () => act('watched') }] : []),
    { label: 'Bir listeme koy', Icon: FolderPlus, onSelect: () => setPicking(true) },
    { label, Icon: Trash2, onSelect: () => act(control) },
  ]

  return (
    <li
      data-theme="dark"
      className="group relative h-[15.5rem] animate-fade-in rounded-[32px] has-[[aria-expanded=true]]:z-20 max-md:not-first:-mt-[8.25rem] max-md:shadow-[0_-10px_30px_-8px_rgb(0_0_0/0.55)] md:h-auto md:aspect-[1.55] md:rounded-[28px]"
    >
      <Link to={routes.media(media)} className="absolute inset-0 overflow-hidden rounded-[inherit] bg-surface">
        <Artwork
          src={media.backdropSmallUrl ?? media.posterSmallUrl}
          alt=""
          className="absolute inset-0 size-full object-[center_30%] transition-[opacity,transform] duration-(--motion-poster) ease-standard group-hover:scale-[1.03]"
        />
        <span aria-hidden className="absolute inset-0 rounded-[inherit] bg-[linear-gradient(180deg,rgb(8_9_11/0.72)_0%,rgb(8_9_11/0.3)_38%,transparent_66%)] shadow-[inset_0_0_0_1px_rgb(255_255_255/0.16),inset_0_1px_1px_rgb(255_255_255/0.28)]" />
        <span className="absolute inset-x-0 top-0 block py-4 pr-28 pl-6">
          <span className="line-clamp-1 text-[21px] leading-tight font-bold tracking-[-0.02em] text-media-fg md:line-clamp-2 md:text-[23px]">{media.title}</span>
          <span className="mt-1 block truncate text-[14px] text-media-muted">
            {[formatMediaMeta(media), item.matchPercent !== null && view === 'watchlist' && `sana %${item.matchPercent} uygun`].filter(Boolean).join(' · ')}
          </span>
        </span>
        {added && <span className="absolute bottom-5 left-6 hidden text-[13px] text-media-muted opacity-0 transition-opacity duration-(--motion-base) group-hover:opacity-100 md:block">Eklendi: {added}</span>}
      </Link>
      <div className="absolute top-3 right-3 flex items-center">
        {(view === 'watched' || view === 'loved') && (
          <button
            type="button"
            aria-pressed={state.reaction === 'Like'}
            aria-label={`${media.title}: sevdim`}
            onClick={() => act('like')}
            className="grid size-11 place-items-center rounded-full text-media-fg transition-transform duration-(--motion-fast) hover:bg-white/15 active:scale-90"
          >
            <Heart aria-hidden className={cn('size-[21px]', state.reaction === 'Like' && 'fill-current')} />
          </button>
        )}
        <Menu label={`${media.title}: diğer işlemler`} items={items} className="size-11 text-media-fg hover:bg-white/15" />
      </div>
      {failed && (
        <p role="alert" className="absolute inset-x-6 bottom-5 rounded-full bg-media-scrim/80 px-4 py-2 text-[13px] text-media-fg">
          İşlemin kaydedilemedi; önceki durum geri getirildi.
        </p>
      )}
      <AddToListDialog open={picking} onClose={() => setPicking(false)} mediaId={media.id} title={media.title} />
    </li>
  )
}

/** Cards overlap on a phone and sit side by side from `md`. */
export const titleGrid = 'pb-2 md:grid md:grid-cols-2 md:gap-4 xl:grid-cols-3'
