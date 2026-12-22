import { useQueryClient, type InfiniteData } from '@tanstack/react-query'
import { Check, ChevronLeft, Link2, Pencil, Trash2, X } from 'lucide-react'
import { useReducer, useRef, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { formatGenres } from '@/entities/media/format'
import { MatchBadge } from '@/entities/media/ui/MatchBadge'
import { RatingBadge } from '@/entities/media/ui/RatingBadge'
import { useViewerKey } from '@/features/auth/model/useSession'
import { routes } from '@/shared/config/routes'
import { timeAgo } from '@/shared/lib/relativeTime'
import { Artwork } from '@/shared/ui/Artwork'
import { Button } from '@/shared/ui/Button'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { Dialog } from '@/shared/ui/Dialog'
import { ErrorState } from '@/shared/ui/ErrorState'
import { FormAlert } from '@/shared/ui/FormAlert'
import { Skeleton } from '@/shared/ui/Skeleton'
import { listKeys, removeFromList, type ListDetail, type ListItem, type ListSummary } from './api/listsApi'
import { isNotFound, useListDetail, useListMutations } from './hooks/useLists'
import { countLabel, initialOptimistic, optimisticReducer, removeFromDetail, shownValue } from './model/lists'
import { ListFormDialog } from './ui/ListFormDialog'

/** One list: title, description, its titles in list order, edit / delete, and removing titles (optimistic). */
export function ListDetailPage() {
  const { listId = '' } = useParams()
  const query = useListDetail(listId)
  const [dialog, setDialog] = useState<'edit' | 'delete' | null>(null)
  const list = query.data?.pages[0]?.list
  const items = query.data?.pages.flatMap((p) => p.items) ?? []

  if (query.isPending) return <DetailSkeleton />
  if (query.isError && !list) {
    return (
      <div className="px-(--gutter) pt-10 pb-20">
        {isNotFound(query.error) ? (
          <div className="flex flex-col items-center rounded-card border border-dashed border-line-strong px-6 py-14 text-center">
            <p className="font-display text-[1.44rem] leading-tight font-semibold text-fg">Bu liste bulunamadı.</p>
            <p className="mt-2 max-w-md text-[14.5px] text-fg-muted">Silinmiş olabilir ya da sana ait değil.</p>
            <Link to={routes.lists} className={buttonVariants({ variant: 'ghost', size: 'sm', className: 'mt-5' })}>Listelerime dön</Link>
          </div>
        ) : (
          <ErrorState title="Liste şu an yüklenemedi." description="Bağlantını kontrol edip tekrar dene." onRetry={() => void query.refetch()} />
        )}
      </div>
    )
  }
  if (!list) return null

  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <Link to={routes.lists} className="inline-flex items-center gap-1 text-[13.5px] text-fg-muted hover:text-fg">
        <ChevronLeft aria-hidden className="size-4" /> Listelerim
      </Link>
      <header className="mt-5 flex flex-wrap items-end justify-between gap-x-6 gap-y-5 animate-rise-in">
        <div className="min-w-0 max-w-3xl">
          <p className="text-eyebrow font-medium text-fg-muted uppercase">
            Liste · {countLabel(list.itemCount)}
            <span className="normal-case tracking-normal"> · {timeAgo(list.updatedAtUtc)} güncellendi{list.isPublic && ' · herkese açık'}</span>
          </p>
          <h1 className="mt-4 font-display text-display font-semibold break-words text-fg">{list.name}</h1>
          {list.description && <p className="mt-4 max-w-xl text-[16px] whitespace-pre-line text-fg-muted">{list.description}</p>}
        </div>
        <div className="flex flex-wrap gap-2">
          {list.isPublic && <CopyLinkButton listId={list.id} />}
          <Button variant="secondary" className="border-line-strong bg-surface text-fg" onClick={() => setDialog('edit')}>
            <Pencil aria-hidden /> Düzenle
          </Button>
          <Button variant="ghost" onClick={() => setDialog('delete')} className="hover:text-[#f4a3a6] light:hover:text-[#b42328]">
            <Trash2 aria-hidden /> Sil
          </Button>
        </div>
      </header>

      <div className="mt-9">
        {items.length === 0 ? (
          <div className="flex flex-col items-center rounded-card border border-dashed border-line-strong px-6 py-14 text-center">
            <p className="font-display text-[1.44rem] leading-tight font-semibold text-fg">Bu liste henüz boş.</p>
            <p className="mt-2 max-w-md text-[14.5px] text-fg-muted">Bir film ya da dizi sayfasında “Listeye ekle”yi seç; yapım burada, eklediğin sırayla yer alır.</p>
            <div className="mt-6 flex flex-wrap justify-center gap-2.5">
              <Link to={routes.discover} className={buttonVariants({ variant: 'primary' })}>Keşfet</Link>
              <Link to={routes.trends} className={buttonVariants({ variant: 'ghost' })}>Trendlere bak</Link>
            </div>
          </div>
        ) : (
          <>
            <ListItems list={list} items={items} />
            <div className="mt-10 flex justify-center">
              {query.hasNextPage && (
                <Button variant="secondary" className="border-line-strong bg-surface text-fg" disabled={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
                  {query.isFetchingNextPage ? 'Yükleniyor…' : 'Daha fazla göster'}
                </Button>
              )}
            </div>
          </>
        )}
      </div>

      <ListFormDialog open={dialog === 'edit'} onClose={() => setDialog(null)} list={list} />
      <DeleteListDialog open={dialog === 'delete'} onClose={() => setDialog(null)} list={list} />
    </div>
  )
}

/** Removing is optimistic: the row goes at once and comes back (with a message) if the server refuses. */
function ListItems({ list, items }: { list: ListSummary; items: ListItem[] }) {
  const viewer = useViewerKey()
  const queryClient = useQueryClient()
  const [state, dispatch] = useReducer(optimisticReducer, initialOptimistic)
  const inFlight = useRef(new Set<string>())

  const remove = (item: ListItem) => {
    const id = item.media.id
    if (inFlight.current.has(id)) return
    inFlight.current.add(id)
    dispatch({ type: 'start', key: id, next: false })
    removeFromList(list.id, id)
      .then((change) => {
        queryClient.setQueryData<InfiniteData<ListDetail>>(listKeys.detail(viewer, list.id), (data) => data && removeFromDetail(data, change))
        dispatch({ type: 'settle', key: id })
        void queryClient.invalidateQueries({ queryKey: listKeys.pages(viewer) })
      })
      .catch(() => dispatch({ type: 'fail', key: id }))
      .finally(() => inFlight.current.delete(id))
  }

  const visible = items.filter((item) => shownValue(state, item.media.id, true))
  const failed = state.failed ? items.find((i) => i.media.id === state.failed) : undefined

  return (
    <>
      {failed && (
        <div className="mb-4">
          <FormAlert>“{failed.media.title}” listeden çıkarılamadı; geri getirildi.</FormAlert>
        </div>
      )}
      <ol className="grid grid-cols-1 gap-3 xl:grid-cols-2" aria-label={`${list.name} yapımları`}>
        {visible.map((item) => (
          <ListItemRow key={item.media.id} item={item} onRemove={() => remove(item)} />
        ))}
      </ol>
    </>
  )
}

function ListItemRow({ item, onRemove }: { item: ListItem; onRemove: () => void }) {
  const { media } = item
  return (
    <li className="flex animate-fade-in gap-4 rounded-card border border-line bg-surface/40 p-3 transition-colors duration-(--motion-base) hover:border-line-strong sm:pr-4">
      <Link to={routes.media(media)} className="shrink-0 rounded-md" tabIndex={-1} aria-hidden>
        <Artwork src={media.posterSmallUrl} alt="" className="aspect-[2/3] w-[4.75rem] rounded-md border border-line sm:w-[5.5rem]" />
      </Link>
      <div className="flex min-w-0 flex-1 flex-col">
        <div className="flex items-start justify-between gap-3">
          <Link to={routes.media(media)} className="min-w-0 rounded font-display text-[1.04rem] leading-tight font-semibold text-fg hover:text-emphasis sm:text-[1.12rem]">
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
          <span>{timeAgo(item.addedAtUtc)} eklendi</span>
        </div>
        <div className="mt-auto flex pt-3">
          <button
            type="button"
            onClick={onRemove}
            aria-label={`${media.title} listeden çıkar`}
            className="inline-flex h-9 items-center gap-1.5 rounded-full border border-line px-3.5 text-[13px] text-fg-muted transition-colors duration-(--motion-fast) hover:border-dislike/50 hover:text-[#f4a3a6] light:hover:text-[#b42328]"
          >
            <X aria-hidden className="size-4" /> Listeden çıkar
          </button>
        </div>
      </div>
    </li>
  )
}

function DeleteListDialog({ open, onClose, list }: { open: boolean; onClose: () => void; list: ListSummary }) {
  const navigate = useNavigate()
  const { remove } = useListMutations()
  const cancelRef = useRef<HTMLButtonElement>(null)

  return (
    <Dialog
      open={open}
      onClose={onClose}
      initialFocus={cancelRef}
      title="Liste silinsin mi?"
      description={<>“{list.name}” ve içindeki {countLabel(list.itemCount).toLowerCase()} kaydı silinir. Yapımlar, izleme listen ve diğer listelerin etkilenmez.</>}
    >
      {remove.isError && <div className="mb-4"><FormAlert>Liste silinemedi. Tekrar dene.</FormAlert></div>}
      <div className="flex flex-col-reverse gap-2.5 sm:flex-row sm:justify-end">
        <Button ref={cancelRef} variant="ghost" onClick={onClose}>Vazgeç</Button>
        <Button
          variant="secondary"
          className="border-dislike/50 bg-dislike/15 text-[#f4a3a6] hover:border-dislike/70 hover:bg-dislike/25 light:text-[#b42328]"
          disabled={remove.isPending}
          aria-busy={remove.isPending || undefined}
          onClick={() => remove.mutate(list.id, { onSuccess: () => navigate(routes.lists, { replace: true }) })}
        >
          <Trash2 aria-hidden /> {remove.isPending ? 'Siliniyor…' : 'Listeyi sil'}
        </Button>
      </div>
    </Dialog>
  )
}

function DetailSkeleton() {
  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10" aria-busy="true" aria-label="Liste yükleniyor">
      <Skeleton className="h-4 w-24" />
      <Skeleton className="mt-8 h-3 w-48" />
      <Skeleton className="mt-5 h-14 w-2/3 max-w-xl" />
      <div className="mt-10 grid grid-cols-1 gap-3 xl:grid-cols-2">
        {Array.from({ length: 4 }, (_, i) => <Skeleton key={i} className="h-[9.5rem]" />)}
      </div>
    </div>
  )
}

/** Copies the public address of a shared list; says so for a moment, or shows the address when the clipboard is unavailable. */
function CopyLinkButton({ listId }: { listId: string }) {
  const [state, setState] = useState<'idle' | 'copied' | 'manual'>('idle')
  const url = `${window.location.origin}${routes.sharedList(listId)}`
  const copy = () => {
    void navigator.clipboard
      .writeText(url)
      .then(() => {
        setState('copied')
        window.setTimeout(() => setState('idle'), 2400)
      })
      .catch(() => setState('manual'))
  }
  if (state === 'manual') {
    return (
      <input readOnly value={url} aria-label="Liste bağlantısı" onFocus={(e) => e.currentTarget.select()} autoFocus className="h-11 w-64 max-w-full rounded-full border border-line-strong bg-surface px-4 text-[13.5px] text-fg" />
    )
  }
  return (
    <Button variant="secondary" className="border-line-strong bg-surface text-fg" onClick={copy}>
      {state === 'copied' ? <Check aria-hidden /> : <Link2 aria-hidden />}
      <span aria-live="polite">{state === 'copied' ? 'Bağlantı kopyalandı' : 'Bağlantıyı kopyala'}</span>
    </Button>
  )
}
