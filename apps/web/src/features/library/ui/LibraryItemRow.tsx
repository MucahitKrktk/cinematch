import { useQueryClient, type InfiniteData } from '@tanstack/react-query'
import { Bookmark, BookmarkCheck, Eye, EyeOff, Heart, ThumbsDown, ThumbsUp, type LucideIcon } from 'lucide-react'
import { useCallback } from 'react'
import { Link } from 'react-router'
import { formatGenres } from '@/entities/media/format'
import { MatchBadge } from '@/entities/media/ui/MatchBadge'
import { RatingBadge } from '@/entities/media/ui/RatingBadge'
import type { InteractionState } from '@/features/interactions/api/interactionsApi'
import { useMediaInteractions } from '@/features/interactions/hooks/useMediaInteractions'
import { AddToListButton } from '@/features/lists/ui/AddToList'
import type { DetailControl } from '@/features/interactions/model/interactionState'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { Artwork } from '@/shared/ui/Artwork'
import type { LibraryItem, LibraryPage } from '../api/libraryApi'
import { addedLabel, belongsToView, viewCopy, type LibraryView } from '../model/libraryParams'

interface LibraryItemRowProps {
  item: LibraryItem
  view: LibraryView
  queryKey: readonly unknown[]
}

/** One archive entry: poster, editorial title, essentials, when it entered this view, and inline actions. */
export function LibraryItemRow({ item, view, queryKey }: LibraryItemRowProps) {
  const queryClient = useQueryClient()
  const { media } = item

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

  const interactions = useMediaInteractions({ mediaId: media.id, serverState: item.state, source: 'Library', onServerState })
  const state = interactions.state ?? item.state

  if (!belongsToView(view, state)) {
    return (
      <li className="flex animate-fade-in items-center justify-between gap-3 rounded-card border border-dashed border-line-strong px-4 py-3 text-[13.5px] text-fg-muted">
        <span className="min-w-0 truncate">
          “{media.title}” {view === 'watchlist' && state.isWatched ? 'izlendi olarak işaretlendi.' : 'bu listeden çıkarıldı.'}
        </span>
        <UndoButton view={view} act={interactions.act} watchedMovedIt={view === 'watchlist' && state.isWatched} />
      </li>
    )
  }

  const added = addedLabel(item.addedAtUtc)
  const controls: { control: DetailControl; on: boolean; label: [string, string]; Icon: LucideIcon; OnIcon?: LucideIcon; tone: string }[] = [
    { control: 'watched', on: state.isWatched, label: ['İzledim', 'İzlemedim olarak işaretle'], Icon: Eye, OnIcon: EyeOff, tone: 'border-like/50 bg-like/15 text-[#86e3b4] light:border-[#1f7a4d]/40 light:bg-[#e3f4ea] light:text-[#1f7a4d]' },
    { control: 'watchlist', on: state.inWatchlist, label: ['İzleme listesine ekle', 'İzleme listesinden çıkar'], Icon: Bookmark, OnIcon: BookmarkCheck, tone: 'border-cream/55 bg-cream/12 text-cream light:border-emphasis/50 light:bg-emphasis/10 light:text-emphasis' },
    { control: 'favorite', on: state.isFavorite, label: ['Favorilere ekle', 'Favorilerden çıkar'], Icon: Heart, tone: 'border-cream/55 bg-cream/12 text-cream light:border-emphasis/50 light:bg-emphasis/10 light:text-emphasis [&_svg]:fill-current' },
    { control: 'like', on: state.reaction === 'Like', label: ['Beğendim', 'Beğeniyi kaldır'], Icon: ThumbsUp, tone: 'border-like/50 bg-like/15 text-[#86e3b4] light:border-[#1f7a4d]/40 light:bg-[#e3f4ea] light:text-[#1f7a4d] [&_svg]:fill-current' },
    { control: 'dislike', on: state.reaction === 'Dislike', label: ['Beğenmedim', 'Beğenmemeyi kaldır'], Icon: ThumbsDown, tone: 'border-dislike/50 bg-dislike/15 text-[#f4a3a6] light:border-[#b42328]/40 light:bg-[#fbe7e7] light:text-[#b42328]' },
  ]

  return (
    // Phone: actions take the full card width under poster and text; from sm they sit in the text column.
    <li className="group grid animate-fade-in grid-cols-[auto_minmax(0,1fr)] gap-x-4 rounded-card border border-line bg-surface/40 p-3 transition-colors duration-(--motion-base) hover:border-line-strong sm:pr-4">
      <Link to={routes.media(media)} className="shrink-0 self-start rounded-md sm:row-span-2" tabIndex={-1} aria-hidden>
        <Artwork src={media.posterSmallUrl} alt="" className="aspect-[2/3] w-[4.75rem] rounded-md border border-line sm:w-[5.5rem]" />
      </Link>
      <div className="flex min-w-0 flex-col">
        <div className="flex items-start justify-between gap-3">
          <Link to={routes.media(media)} className="min-w-0 rounded font-display text-[1.3rem] leading-tight font-semibold text-fg hover:text-emphasis sm:text-[1.4rem]">
            <span className="line-clamp-2">{media.title}</span>
          </Link>
          {item.matchPercent != null && <span className="hidden shrink-0 pt-1 sm:block"><MatchBadge percent={item.matchPercent} surface /></span>}
        </div>
        <p className="mt-1 truncate text-[13px] text-fg-muted">
          {[media.year, media.type === 'TvShow' ? 'Dizi' : 'Film', formatGenres(media.genres, 2)].filter(Boolean).join(' · ')}
        </p>
        <div className="mt-1.5 flex flex-wrap items-center gap-x-3 gap-y-1 text-[12.5px] text-fg-subtle [&>span]:text-fg-muted">
          {/* On a phone the badge would squeeze the title into a narrow column, so it moves down here. */}
          {item.matchPercent != null && <div className="sm:hidden"><MatchBadge percent={item.matchPercent} surface /></div>}
          {media.rating && <RatingBadge rating={media.rating} />}
          {added && <span>{added} {viewCopy[view].added}</span>}
        </div>
      </div>
      <div className="col-span-2 sm:col-span-1 sm:col-start-2 sm:self-end">
        <div className="flex flex-wrap gap-1.5 pt-3 max-sm:justify-between" role="group" aria-label={`${media.title} işlemleri`}>
          {controls.map(({ control, on, label, Icon, OnIcon, tone }) => {
            const Glyph = on && OnIcon ? OnIcon : Icon
            return (
              <button
                key={control}
                type="button"
                aria-pressed={on}
                aria-label={on ? label[1] : label[0]}
                title={on ? label[1] : label[0]}
                onClick={() => interactions.act(control)}
                className={cn(
                  'grid size-9 place-items-center rounded-full border transition-[background-color,border-color,color,transform] duration-(--motion-fast) ease-standard active:scale-95',
                  on ? tone : 'border-line text-fg-muted hover:border-line-strong hover:text-fg',
                )}
              >
                <Glyph aria-hidden className="size-4" />
              </button>
            )
          })}
          <AddToListButton mediaId={media.id} title={media.title} variant="row" />
        </div>
        {interactions.failed && (
          <p role="alert" className="mt-2 text-[12.5px] text-[#f4b1b3]">İşlemin kaydedilemedi; önceki durum geri getirildi.</p>
        )}
      </div>
    </li>
  )
}

function UndoButton({ view, act, watchedMovedIt }: { view: LibraryView; act: (control: DetailControl) => void; watchedMovedIt: boolean }) {
  const control: DetailControl = watchedMovedIt ? 'watched' : view === 'watchlist' ? 'watchlist' : view === 'watched' ? 'watched' : view === 'favorites' ? 'favorite' : 'like'
  // "Watched" removed it from the watchlist: undoing restores both (unwatch, then re-add).
  const undo = () => {
    act(control)
    if (watchedMovedIt) act('watchlist')
  }
  return (
    <button type="button" onClick={undo} className="shrink-0 rounded-full px-3 py-1 font-medium text-fg hover:bg-overlay-hover">
      Geri al
    </button>
  )
}
