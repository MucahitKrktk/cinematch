import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Clock, Compass, CornerDownLeft, Gem, Search, Sparkles, Star, TrendingUp, X, type LucideIcon } from 'lucide-react'
import { useEffect, useId, useMemo, useRef, useState, type ReactNode } from 'react'
import { useNavigate } from 'react-router'
import { formatRating } from '@/entities/media/format'
import type { MediaSummary } from '@/entities/media/model'
import { initials } from '@/features/auth/model/initials'
import { useViewerKey } from '@/features/auth/model/useSession'
import { catalogKeys, fetchCatalogPage, fetchSearch, type PersonSummary } from '@/features/catalog/api/catalogApi'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { useDebouncedValue } from '@/shared/lib/useDebouncedValue'
import { Artwork } from '@/shared/ui/Artwork'
import { addRecentSearch, readRecentSearches, removeRecentSearch } from '../model/recentSearches'
import { useFocusTrap } from '@/shared/lib/useFocusTrap'

const DEBOUNCE_MS = 250
const MIN_LENGTH = 2

type Item =
  | { kind: 'media'; id: string; media: MediaSummary; matchPercent: number | null }
  | { kind: 'person'; id: string; person: PersonSummary }
  | { kind: 'recent'; id: string; query: string }
  | { kind: 'shortcut'; id: string; label: string; to: string; Icon: LucideIcon }
  | { kind: 'all'; id: string; query: string }

const shortcuts: Extract<Item, { kind: 'shortcut' }>[] = [
  { kind: 'shortcut', id: 's-trending', label: 'Bu hafta yükselenler', to: '/discover?collection=trending', Icon: TrendingUp },
  { kind: 'shortcut', id: 's-top', label: 'Yüksek puanlılar', to: '/discover?collection=top-rated', Icon: Star },
  { kind: 'shortcut', id: 's-gems', label: 'Gizli cevherler', to: '/discover?collection=hidden-gems', Icon: Gem },
  { kind: 'shortcut', id: 's-discover', label: 'Keşfet', to: routes.discover, Icon: Compass },
]

/**
 * ⌘K palette: recent searches, trending titles and shortcuts when empty; grouped title/people results while typing.
 * Debounced (250ms) and cancelling: a superseded query's request is aborted, never rendered.
 */
export function SearchPalette({ initialQuery, onClose }: { initialQuery: string; onClose: () => void }) {
  const navigate = useNavigate()
  const viewer = useViewerKey()
  const inputRef = useRef<HTMLInputElement>(null)
  const dialogRef = useRef<HTMLDivElement>(null)
  useFocusTrap(dialogRef, true)
  const listId = useId()
  const [text, setText] = useState(initialQuery)
  const [recent, setRecent] = useState(() => readRecentSearches(viewer))
  const [active, setActive] = useState(0)

  const trimmed = text.trim()
  const debounced = useDebouncedValue(trimmed, DEBOUNCE_MS)
  const searching = debounced.length >= MIN_LENGTH

  const results = useQuery({
    queryKey: catalogKeys.search(debounced, viewer),
    queryFn: ({ signal }) => fetchSearch(debounced, signal),
    enabled: searching,
    placeholderData: keepPreviousData,
    staleTime: 60_000,
  })
  const trending = useQuery({
    queryKey: catalogKeys.trending(viewer),
    queryFn: ({ signal }) => fetchCatalogPage('pageSize=5&sort=Popularity', 1, signal),
    enabled: trimmed.length === 0,
    staleTime: 5 * 60_000,
  })

  const sections = useMemo(() => {
    if (trimmed.length === 0) {
      return [
        { title: 'Son aramalar', items: recent.map((q): Item => ({ kind: 'recent', id: `r-${q}`, query: q })) },
        {
          title: 'Şu an popüler',
          items: (trending.data?.items ?? []).map(
            (i): Item => ({ kind: 'media', id: `m-${i.media.id}`, media: i.media, matchPercent: i.matchPercent }),
          ),
        },
        { title: 'Keşfet', items: shortcuts },
      ].filter((s) => s.items.length > 0)
    }
    const data = results.data
    return [
      { title: 'Filmler ve Diziler', items: (data?.media ?? []).map((i): Item => ({ kind: 'media', id: `m-${i.media.id}`, media: i.media, matchPercent: i.matchPercent })) },
      { title: 'Kişiler', items: (data?.people ?? []).map((p): Item => ({ kind: 'person', id: `p-${p.id}`, person: p })) },
      ...(trimmed.length >= MIN_LENGTH ? [{ title: '', items: [{ kind: 'all', id: 'all', query: trimmed } as Item] }] : []),
    ].filter((s) => s.items.length > 0)
  }, [trimmed, recent, trending.data, results.data])

  const flat = sections.flatMap((s) => s.items)
  const activeIndex = flat.length === 0 ? -1 : Math.min(active, flat.length - 1)

  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null
    inputRef.current?.focus()
    const scrollY = window.scrollY
    document.body.style.overflow = 'hidden'
    return () => {
      document.body.style.overflow = ''
      window.scrollTo({ top: scrollY })
      if (previous?.isConnected) previous.focus({ preventScroll: true }) // back to the trigger
    }
  }, [])

  const remember = (query: string) => setRecent(addRecentSearch(viewer, query))

  const select = (item: Item) => {
    switch (item.kind) {
      case 'media':
        if (trimmed) remember(trimmed)
        navigate(routes.movie(item.media.id))
        break
      case 'person':
        if (trimmed) remember(trimmed)
        navigate(`/discover?person=${item.person.id}`)
        break
      case 'recent':
        setText(item.query)
        setActive(0)
        return
      case 'shortcut':
        navigate(item.to)
        break
      case 'all':
        remember(item.query)
        navigate(routes.searchFor(item.query))
        break
    }
    onClose()
  }

  const onKeyDown = (event: React.KeyboardEvent) => {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault()
      if (flat.length === 0) return
      const delta = event.key === 'ArrowDown' ? 1 : -1
      setActive((activeIndex + delta + flat.length) % flat.length)
    } else if (event.key === 'Enter') {
      event.preventDefault()
      const item = flat[activeIndex]
      if (item) select(item)
      else if (trimmed.length >= MIN_LENGTH) select({ kind: 'all', id: 'all', query: trimmed })
    } else if (event.key === 'Escape') {
      event.preventDefault()
      onClose()
    }
  }

  useEffect(() => {
    document.getElementById(`${listId}-${activeIndex}`)?.scrollIntoView({ block: 'nearest' })
  }, [activeIndex, listId])

  let index = -1
  const loading = searching && results.isFetching && !results.data

  return (
    <div className="fixed inset-0 z-50 flex items-start justify-center px-3 pt-[max(1rem,10vh)] sm:px-4" onKeyDown={onKeyDown}>
      <div aria-hidden className="absolute inset-0 animate-fade-in bg-black/65 backdrop-blur-sm" onClick={onClose} />
      <div
        ref={dialogRef}
        role="dialog"
        aria-modal="true"
        aria-label="Ara"
        className="relative flex max-h-[min(40rem,85vh)] w-full max-w-[42rem] animate-rise-in flex-col overflow-hidden rounded-[18px] border border-line-strong bg-surface/95 shadow-lift backdrop-blur-xl"
      >
        <div className="flex items-center gap-3 border-b border-line px-5">
          <Search aria-hidden className="size-5 shrink-0 text-fg-subtle" />
          <input
            ref={inputRef}
            value={text}
            onChange={(e) => {
              setText(e.target.value)
              setActive(0)
            }}
            role="combobox"
            aria-expanded={flat.length > 0}
            aria-controls={listId}
            aria-activedescendant={activeIndex >= 0 ? `${listId}-${activeIndex}` : undefined}
            aria-autocomplete="list"
            placeholder="Film, dizi, oyuncu, yönetmen ara..."
            className="h-16 min-w-0 flex-1 bg-transparent text-[17px] text-fg placeholder:text-fg-subtle focus:outline-none"
          />
          {text && (
            <button type="button" onClick={() => setText('')} aria-label="Temizle" className="grid size-8 place-items-center rounded-full text-fg-subtle hover:bg-overlay-hover hover:text-fg">
              <X aria-hidden className="size-4" />
            </button>
          )}
          <kbd className="hidden rounded-md bg-overlay-active px-2 py-1 text-[11px] text-fg-muted sm:block">Esc</kbd>
        </div>

        <div id={listId} role="listbox" aria-label="Arama sonuçları" className="overflow-y-auto overscroll-contain p-2">
          {loading && <PaletteSkeleton />}
          {searching && results.isError && <p className="px-4 py-6 text-[14px] text-fg-muted">Arama şu an yapılamıyor. Birazdan tekrar dene.</p>}
          {searching && !loading && results.data && results.data.media.length === 0 && results.data.people.length === 0 && (
            <p className="px-4 py-6 text-[14px] text-fg-muted">“{debounced}” için bir şey bulamadık. Yazımı kontrol et ya da daha kısa bir kelime dene.</p>
          )}
          {trimmed.length > 0 && trimmed.length < MIN_LENGTH && <p className="px-4 py-6 text-[14px] text-fg-subtle">Aramak için en az 2 harf yaz.</p>}

          <div className={cn('transition-opacity duration-(--motion-fast)', results.isPlaceholderData && 'opacity-60')}>
            {sections.map((section) => (
              <div key={section.title || 'footer'} role="group" aria-label={section.title || undefined} className="py-1">
                {section.title && <p className="px-3 pt-2 pb-1.5 text-[11.5px] font-medium tracking-[0.14em] text-fg-subtle uppercase">{section.title}</p>}
                {section.items.map((item) => {
                  index++
                  const i = index
                  return (
                    <Row
                      key={item.id}
                      id={`${listId}-${i}`}
                      active={i === activeIndex}
                      onHover={() => setActive(i)}
                      onSelect={() => select(item)}
                      onRemove={item.kind === 'recent' ? () => setRecent(removeRecentSearch(viewer, item.query)) : undefined}
                    >
                      <ItemContent item={item} />
                    </Row>
                  )
                })}
              </div>
            ))}
          </div>
        </div>

        <div className="hidden items-center gap-4 border-t border-line px-5 py-2.5 text-[11.5px] text-fg-subtle sm:flex">
          <span>↑ ↓ gezin</span>
          <span className="inline-flex items-center gap-1"><CornerDownLeft aria-hidden className="size-3" /> aç</span>
          <span>Esc kapat</span>
        </div>
      </div>
    </div>
  )
}

function Row({ id, active, onHover, onSelect, onRemove, children }: {
  id: string
  active: boolean
  onHover: () => void
  onSelect: () => void
  onRemove: (() => void) | undefined
  children: ReactNode
}) {
  return (
    <div
      id={id}
      role="option"
      aria-selected={active}
      onMouseMove={onHover}
      onClick={onSelect}
      className={cn('group flex cursor-pointer items-center gap-3 rounded-[12px] px-3 py-2 transition-colors duration-(--motion-instant)', active ? 'bg-overlay-active' : 'hover:bg-overlay-hover')}
    >
      {children}
      {onRemove && (
        <button
          type="button"
          aria-label="Geçmişten kaldır"
          onClick={(e) => {
            e.stopPropagation()
            onRemove()
          }}
          className="ml-auto grid size-7 place-items-center rounded-full text-fg-subtle opacity-0 group-hover:opacity-100 hover:text-fg focus:opacity-100"
        >
          <X aria-hidden className="size-3.5" />
        </button>
      )}
    </div>
  )
}

function ItemContent({ item }: { item: Item }) {
  switch (item.kind) {
    case 'media': {
      const { media } = item
      return (
        <>
          <Artwork src={media.posterSmallUrl} alt="" className="h-[3.75rem] w-10 shrink-0 rounded-md border border-line" />
          <span className="min-w-0 flex-1">
            <span className="block truncate text-[15px] font-medium text-fg">{media.title}</span>
            <span className="block text-[12.5px] text-fg-muted">{[media.year, media.type === 'TvShow' ? 'Dizi' : 'Film'].filter(Boolean).join(' · ')}</span>
          </span>
          <span className="flex shrink-0 items-center gap-3 text-[12.5px]">
            {item.matchPercent != null && <span className="text-match">%{item.matchPercent}</span>}
            {media.rating && (
              <span className="inline-flex items-center gap-1 text-fg-muted tabular-nums">
                <Star aria-hidden className="size-3 fill-star text-star" />
                {formatRating(media.rating.value)}
              </span>
            )}
          </span>
        </>
      )
    }
    case 'person':
      return (
        <>
          {item.person.profileUrl ? (
            <Artwork src={item.person.profileUrl} alt="" className="size-10 shrink-0 rounded-full border border-line object-top" />
          ) : (
            <span className="grid size-10 shrink-0 place-items-center rounded-full border border-line bg-surface-raised font-display text-[15px] text-fg-muted">
              {initials(item.person.name)}
            </span>
          )}
          <span className="min-w-0">
            <span className="block truncate text-[15px] font-medium text-fg">{item.person.name}</span>
            <span className="block truncate text-[12.5px] text-fg-muted">{item.person.knownFor.join(', ')}</span>
          </span>
        </>
      )
    case 'recent':
      return (
        <>
          <Clock aria-hidden className="size-4 text-fg-subtle" />
          <span className="text-[14.5px] text-fg">{item.query}</span>
        </>
      )
    case 'shortcut':
      return (
        <>
          <item.Icon aria-hidden className="size-4 text-fg-subtle" />
          <span className="text-[14.5px] text-fg">{item.label}</span>
        </>
      )
    case 'all':
      return (
        <>
          <Sparkles aria-hidden className="size-4 text-emphasis" />
          <span className="text-[14.5px] text-fg">
            “{item.query}” için tüm sonuçları gör
          </span>
        </>
      )
  }
}

function PaletteSkeleton() {
  return (
    <div className="space-y-2 p-2" aria-busy="true">
      {Array.from({ length: 4 }, (_, i) => (
        <div key={i} className="flex items-center gap-3">
          <div className="h-[3.75rem] w-10 animate-shimmer rounded-md bg-[linear-gradient(90deg,var(--surface)_25%,var(--surface-raised)_50%,var(--surface)_75%)] bg-[length:200%_100%]" />
          <div className="h-3.5 w-1/2 animate-shimmer rounded bg-[linear-gradient(90deg,var(--surface)_25%,var(--surface-raised)_50%,var(--surface)_75%)] bg-[length:200%_100%]" />
        </div>
      ))}
    </div>
  )
}
