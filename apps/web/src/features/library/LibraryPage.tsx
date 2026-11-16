import { useQuery } from '@tanstack/react-query'
import { Bookmark, Compass, Flame, Heart, Search, SlidersHorizontal } from 'lucide-react'
import { useEffect, useMemo, useState } from 'react'
import { Link, Navigate, NavLink, useParams, useSearchParams } from 'react-router'
import { catalogKeys, fetchFacets } from '@/features/catalog/api/catalogApi'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { useDebouncedValue } from '@/shared/lib/useDebouncedValue'
import { BottomSheet, SheetSection } from '@/shared/ui/BottomSheet'
import { Button } from '@/shared/ui/Button'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ErrorState } from '@/shared/ui/ErrorState'
import { Select } from '@/shared/ui/Select'
import { Skeleton } from '@/shared/ui/Skeleton'
import type { LibraryCounts } from './api/libraryApi'
import { useLibrary } from './hooks/useLibrary'
import { decades, isLibraryView, parseLibraryFilters, toLibrarySearchParams, viewCopy, type DecadeKey, type LibraryFilters, type LibrarySort, type LibraryView } from './model/libraryParams'
import { LibraryItemRow } from './ui/LibraryItemRow'

const tabs: { view: LibraryView; label: string; count: keyof LibraryCounts }[] = [
  { view: 'watchlist', label: 'İzleme Listem', count: 'watchlist' },
  { view: 'watched', label: 'İzlediklerim', count: 'watched' },
  { view: 'favorites', label: 'Favorilerim', count: 'favorites' },
  { view: 'liked', label: 'Beğendiklerim', count: 'liked' },
]

const sortLabels: Record<LibrarySort, string> = { recent: 'Son eklenen', rating: 'Puan', year: 'Yıl', title: 'Ad', match: 'Sana en uygun' }

/** Personal archive: tabs per state, compact filters in the URL, server-side paging. */
export function LibraryPage() {
  const { view } = useParams()
  if (!isLibraryView(view)) return <Navigate to="/library/watchlist" replace />
  return <LibraryView key={view} view={view} />
}

function LibraryView({ view }: { view: LibraryView }) {
  const [params, setParams] = useSearchParams()
  const filters = useMemo(() => parseLibraryFilters(params), [params])
  const { query, queryKey, items, first } = useLibrary(view, filters)
  const facets = useQuery({ queryKey: catalogKeys.facets, queryFn: ({ signal }) => fetchFacets(signal), staleTime: 10 * 60_000 })
  const [text, setText] = useState(filters.q ?? '')
  const debounced = useDebouncedValue(text.trim(), 300)
  const [sheet, setSheet] = useState(false)
  const update = (patch: Partial<Record<keyof LibraryFilters, string | undefined>>) =>
    setParams(toLibrarySearchParams({ ...filters, ...patch } as LibraryFilters), { preventScrollReset: true })

  useEffect(() => {
    if ((filters.q ?? '') !== debounced) setParams(toLibrarySearchParams({ ...filters, q: debounced || undefined } as LibraryFilters), { replace: true })
  }, [debounced, filters, setParams])

  const counts = first?.counts
  const filtered = Boolean(filters.q || filters.type || filters.genre || filters.decade)
  const copy = viewCopy[view]
  const sorts: LibrarySort[] = view === 'watchlist' ? ['recent', 'match', 'rating', 'year', 'title'] : ['recent', 'rating', 'year', 'title']
  const select = 'h-10 rounded-full border border-line bg-surface/60 px-3.5 text-[13.5px] text-fg focus:border-fg-muted focus:outline-none'

  const genreSelect = (
    <Select aria-label="Tür" value={filters.genre ?? ''} onChange={(e) => update({ genre: e.target.value || undefined })} className={select}>
      <option value="">Tüm türler</option>
      {(facets.data?.genres ?? []).map((g) => <option key={g.value} value={g.value}>{g.label}</option>)}
    </Select>
  )
  const decadeSelect = (
    <Select aria-label="Dönem" value={filters.decade ?? ''} onChange={(e) => update({ decade: (e.target.value || undefined) as DecadeKey | undefined })} className={select}>
      <option value="">Tüm yıllar</option>
      {Object.entries(decades).map(([key, d]) => <option key={key} value={key}>{d.label}</option>)}
    </Select>
  )

  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <p className="text-eyebrow font-medium text-fg-muted uppercase">Kütüphanem</p>
      <h1 className="mt-4 font-display text-display font-semibold text-fg">
        {copy.title}<em className="font-medium text-emphasis">{copy.emphasis}</em>
      </h1>

      <nav aria-label="Kütüphane" className="scrollbar-none -mx-(--gutter) mt-7 flex gap-1 overflow-x-auto border-b border-line px-(--gutter)">
        {tabs.map((tab) => (
          <NavLink
            key={tab.view}
            to={`/library/${tab.view}`}
            className={({ isActive }) =>
              cn(
                '-mb-px shrink-0 border-b-2 px-3.5 pb-3 text-[14.5px] whitespace-nowrap transition-colors duration-(--motion-fast)',
                isActive ? 'border-cream font-medium text-fg' : 'border-transparent text-fg-muted hover:text-fg',
              )
            }
          >
            {tab.label}
            {counts && <span className="ml-1.5 text-[12.5px] text-fg-subtle tabular-nums">{counts[tab.count]}</span>}
          </NavLink>
        ))}
      </nav>

      <div className="mt-5 flex flex-wrap items-center gap-2.5">
        <label className="relative w-full sm:w-72">
          <span className="sr-only">Kütüphanede ara</span>
          <Search aria-hidden className="pointer-events-none absolute top-1/2 left-4 size-4 -translate-y-1/2 text-fg-subtle" />
          <input value={text} onChange={(e) => setText(e.target.value)} placeholder="Kütüphanende ara" className="h-10 w-full rounded-full border border-line bg-surface/60 pr-4 pl-10 text-[14px] text-fg placeholder:text-fg-subtle focus:border-fg-muted focus:outline-none" />
        </label>
        <div role="radiogroup" aria-label="Yapım türü" className="flex h-10 items-center gap-0.5 rounded-full border border-line bg-surface/60 p-1 max-sm:w-full">
          {([undefined, 'movie', 'tv'] as const).map((t) => (
            <button key={t ?? 'all'} type="button" role="radio" aria-checked={filters.type === t} onClick={() => update({ type: t })}
              className={cn('h-8 rounded-full px-3.5 text-[13.5px] transition-colors max-sm:flex-1', filters.type === t ? 'bg-surface-raised text-fg shadow-[inset_0_0_0_1px_var(--line-strong)]' : 'text-fg-muted hover:text-fg')}>
              {t === 'movie' ? 'Film' : t === 'tv' ? 'Dizi' : 'Tümü'}
            </button>
          ))}
        </div>
        <div className="hidden gap-2.5 lg:flex">{genreSelect}{decadeSelect}</div>
        <button type="button" onClick={() => setSheet(true)} className="inline-flex h-10 items-center gap-2 rounded-full border border-line bg-surface/60 px-4 text-[13.5px] text-fg lg:hidden">
          <SlidersHorizontal aria-hidden className="size-4" /> Filtreler{filters.genre || filters.decade ? ' ·' : ''}
        </button>
        <label className="ml-auto">
          <span className="sr-only">Sırala</span>
          <Select value={filters.sort ?? 'recent'} onChange={(e) => update({ sort: e.target.value === 'recent' ? undefined : e.target.value })} className={select}>
            {sorts.map((s) => <option key={s} value={s}>{sortLabels[s]}</option>)}
          </Select>
        </label>
      </div>

      <div className="mt-7">
        {query.isPending ? (
          <ul className="grid gap-3 xl:grid-cols-2" aria-busy="true">
            {Array.from({ length: 6 }, (_, i) => <li key={i}><Skeleton className="h-[9.5rem]" /></li>)}
          </ul>
        ) : query.isError && items.length === 0 ? (
          <ErrorState title="Kütüphanen şu an yüklenemedi." onRetry={() => void query.refetch()} />
        ) : items.length === 0 ? (
          filtered ? (
            <EmptyPanel title="Bu filtrelerle eşleşen bir yapım yok." action={<Button variant="ghost" size="sm" onClick={() => setParams(new URLSearchParams())}>Filtreleri temizle</Button>} />
          ) : (
            <ViewEmpty view={view} />
          )
        ) : (
          <>
            <ul className={cn('grid gap-3 transition-opacity duration-(--motion-base) xl:grid-cols-2', query.isPlaceholderData && 'opacity-55')}>
              {items.map((item) => <LibraryItemRow key={item.media.id} item={item} view={view} queryKey={queryKey} />)}
            </ul>
            {query.hasNextPage && (
              <div className="mt-8 flex justify-center">
                <Button variant="secondary" className="border-line-strong bg-surface text-fg" disabled={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
                  {query.isFetchingNextPage ? 'Yükleniyor…' : 'Daha fazla göster'}
                </Button>
              </div>
            )}
          </>
        )}
      </div>

      <BottomSheet open={sheet} onClose={() => setSheet(false)} total={first?.totalCount ?? 0}>
        <SheetSection title="Tür">{genreSelect}</SheetSection>
        <SheetSection title="Dönem">{decadeSelect}</SheetSection>
      </BottomSheet>
    </div>
  )
}

function EmptyPanel({ title, body, action }: { title: string; body?: string; action?: React.ReactNode }) {
  return (
    <div className="flex flex-col items-center rounded-card border border-dashed border-line-strong px-6 py-14 text-center">
      <p className="font-display text-[1.8rem] leading-tight font-semibold text-balance text-fg">{title}</p>
      {body && <p className="mt-2 max-w-md text-[14.5px] text-fg-muted">{body}</p>}
      {action && <div className="mt-6 flex flex-wrap justify-center gap-2.5">{action}</div>}
    </div>
  )
}

const empty: Record<LibraryView, { title: string; body: string; Icon: typeof Bookmark }> = {
  watchlist: { title: 'İzleme listen henüz boş.', body: 'Merak ettiğin yapımları + ile ekle; hepsi burada seni bekler.', Icon: Bookmark },
  watched: { title: 'Henüz izlediğin bir yapımı işaretlemedin.', body: 'İzlediklerini işaretledikçe arşivin ve zevk profilin şekillenir.', Icon: Flame },
  favorites: { title: 'Henüz bir favorin yok.', body: 'Kalbini çalan yapımları favorilerine ekle.', Icon: Heart },
  liked: { title: 'Henüz beğendiğin bir yapım yok.', body: 'Swipe’ta sağa kaydırdıkların burada birikir.', Icon: Heart },
}

function ViewEmpty({ view }: { view: LibraryView }) {
  const { title, body } = empty[view]
  return (
    <EmptyPanel
      title={title}
      body={body}
      action={
        <>
          <Link to={routes.swipe} className={buttonVariants({ variant: 'primary', size: 'sm' })}><Flame aria-hidden /> Film Swipe</Link>
          <Link to={routes.discover} className={buttonVariants({ variant: 'secondary', size: 'sm', className: 'border-line-strong bg-surface text-fg' })}><Compass aria-hidden /> Keşfet</Link>
        </>
      }
    />
  )
}
