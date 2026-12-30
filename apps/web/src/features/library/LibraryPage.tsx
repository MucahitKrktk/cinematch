import { useQuery } from '@tanstack/react-query'
import { Compass, Heart, Search, SlidersHorizontal } from 'lucide-react'
import { useEffect, useMemo, useState } from 'react'
import { Link, Navigate, useParams, useSearchParams } from 'react-router'
import { catalogKeys, fetchFacets } from '@/features/catalog/api/catalogApi'
import { routes } from '@/shared/config/routes'
import { SwipeIcon } from '@/shared/ui/SwipeIcon'
import { ListFolders } from '@/features/lists/ui/ListFolders'
import { cn } from '@/shared/lib/cn'
import { useDebouncedValue } from '@/shared/lib/useDebouncedValue'
import { Ambient } from '@/shared/ui/Ambient'
import { BottomSheet, SheetSection } from '@/shared/ui/BottomSheet'
import { Button } from '@/shared/ui/Button'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ErrorState } from '@/shared/ui/ErrorState'
import { Select } from '@/shared/ui/Select'
import { Skeleton } from '@/shared/ui/Skeleton'
import { useLibrary } from './hooks/useLibrary'
import { decades, isLibraryView, parseLibraryFilters, toLibrarySearchParams, type DecadeKey, type LibraryFilters, type LibrarySort, type LibraryView } from './model/libraryParams'
import { titleGrid, TitleCard } from './ui/TitleCard'

const sortLabels: Record<LibrarySort, string> = { recent: 'Son eklenen', rating: 'Puan', year: 'Yıl', title: 'Ad', match: 'Sana en uygun' }

/** "Filmlerim": what will be watched (Listem) and what has been (Kütüphanem). Filters live in the URL, paging is the server's. */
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
    <div className="relative isolate px-(--gutter) pt-4 pb-20 sm:pt-8">
      <Ambient src={items[0]?.media.backdropSmallUrl} className="top-[calc(-1*var(--topbar-h))]" />
      <h1 className="text-display font-bold text-fg">Filmlerim</h1>

      <nav aria-label="Filmlerim" className="mt-4 flex gap-6">
        <PlaceLink to="/library/watchlist" active={view === 'watchlist'} label="Listem" count={counts?.watchlist} />
        <PlaceLink to="/library/watched" active={view !== 'watchlist'} label="Kütüphanem" count={counts?.watched} />
      </nav>

      {view === 'watchlist' && <div className="mt-7"><ListFolders /></div>}

      <div className="mt-7 flex flex-wrap items-center gap-2.5">
        {view !== 'watchlist' && (
          <Link
            to={view === 'loved' ? '/library/watched' : '/library/loved'}
            aria-current={view === 'loved' ? 'true' : undefined}
            className={buttonVariants({ variant: view === 'loved' ? 'primary' : 'quiet', className: 'h-10 px-4 text-[14px]' })}
          >
            <Heart aria-hidden className={cn(view === 'loved' && 'fill-current')} /> Sevdiklerim
            {counts && <span className="tabular-nums opacity-70">{counts.loved}</span>}
          </Link>
        )}
        <label className="relative w-full sm:w-72">
          <span className="sr-only">Filmlerinde ara</span>
          <Search aria-hidden className="pointer-events-none absolute top-1/2 left-4 size-4 -translate-y-1/2 text-fg-subtle" />
          <input value={text} onChange={(e) => setText(e.target.value)} placeholder="Filmlerinde ara" className="h-10 w-full rounded-full border border-line bg-surface/60 pr-4 pl-10 text-[14px] text-fg placeholder:text-fg-subtle focus:border-fg-muted focus:outline-none" />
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
          <ul className={titleGrid} aria-busy="true">
            {Array.from({ length: 6 }, (_, i) => <li key={i} className="max-md:not-first:-mt-[8.25rem]"><Skeleton className="h-[15.5rem] rounded-[32px] md:aspect-[1.55] md:h-auto" /></li>)}
          </ul>
        ) : query.isError && items.length === 0 ? (
          <ErrorState title="Filmlerin şu an yüklenemedi." onRetry={() => void query.refetch()} />
        ) : items.length === 0 ? (
          filtered ? (
            <EmptyPanel title="Bu filtrelerle eşleşen bir yapım yok." action={<Button variant="ghost" size="sm" onClick={() => setParams(new URLSearchParams())}>Filtreleri temizle</Button>} />
          ) : (
            <ViewEmpty view={view} />
          )
        ) : (
          <>
            <ul className={cn(titleGrid, 'transition-opacity duration-(--motion-base)', query.isPlaceholderData && 'opacity-55')}>
              {items.map((item) => <TitleCard key={item.media.id} item={item} view={view} queryKey={queryKey} />)}
            </ul>
            {query.hasNextPage && (
              <div className="mt-8 flex justify-center">
                <Button variant="quiet" disabled={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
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
    <div className="flex flex-col items-center rounded-[28px] bg-overlay-active px-6 py-14 text-center">
      <p className="font-display text-[1.44rem] leading-tight font-semibold text-balance text-fg">{title}</p>
      {body && <p className="mt-2 max-w-md text-[14.5px] text-fg-muted">{body}</p>}
      {action && <div className="mt-6 flex flex-wrap justify-center gap-2.5">{action}</div>}
    </div>
  )
}

const empty: Record<LibraryView, { title: string; body: string }> = {
  watchlist: { title: 'Listen henüz boş.', body: 'Kaydırırken yukarı at ya da bir filmde “Listeme ekle”ye dokun; hepsi burada seni bekler.' },
  watched: { title: 'Kütüphanen henüz boş.', body: 'Daha önce izlediklerini “Kütüphaneme ekle” ile işaretle; önerilerin de onlara göre şekillenir.' },
  loved: { title: 'Henüz kalp verdiğin bir yapım yok.', body: 'İzlediklerin arasından sevdiklerine kalp ver; önerilerini en çok onlar yönlendirir.' },
}

function PlaceLink({ to, active, label, count }: { to: string; active: boolean; label: string; count: number | undefined }) {
  return (
    <Link
      to={to}
      aria-current={active ? 'page' : undefined}
      className={cn('text-[21px] font-semibold tracking-[-0.02em] transition-colors duration-(--motion-fast)', active ? 'text-fg' : 'text-fg-subtle hover:text-fg-muted')}
    >
      {label} {count !== undefined && <span className="text-[16px] font-medium text-fg-muted tabular-nums">{count}</span>}
    </Link>
  )
}

function ViewEmpty({ view }: { view: LibraryView }) {
  const { title, body } = empty[view]
  return (
    <EmptyPanel
      title={title}
      body={body}
      action={
        <>
          <Link to={routes.swipe} className={buttonVariants({ variant: 'primary', size: 'sm' })}><SwipeIcon aria-hidden /> Kaydır</Link>
          <Link to={routes.discover} className={buttonVariants({ variant: 'quiet', size: 'sm' })}><Compass aria-hidden /> Keşfet</Link>
        </>
      }
    />
  )
}
