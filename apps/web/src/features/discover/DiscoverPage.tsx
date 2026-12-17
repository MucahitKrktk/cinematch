import { useQuery } from '@tanstack/react-query'
import { SlidersHorizontal, X } from 'lucide-react'
import { useCallback, useMemo, useState } from 'react'
import { useSearchParams } from 'react-router'
import { moods } from '@/entities/mood/moods'
import { catalogKeys, fetchFacets } from '@/features/catalog/api/catalogApi'
import { useCatalogResults } from '@/features/catalog/hooks/useCatalogResults'
import { activeFilterCount, emptyFilters, parseFilters, patchedSearchParams, sortKeyFromApi, toSearchParams, type CatalogFilters, type FilterPatch, type SortKey, type TypeFilter } from '@/features/catalog/model/filters'
import { ResultsGrid } from '@/features/catalog/ui/ResultsGrid'
import { liveSearchParams } from '@/shared/lib/liveSearchParams'
import { Popover } from '@/shared/ui/Popover'
import { SegmentedControl } from '@/shared/ui/SegmentedControl'
import { Select } from '@/shared/ui/Select'
import { countryLabel, languageLabel, runtimeLabel, sortLabels, yearLabel } from './model/labels'
import { DiscoverShortcuts } from './ui/DiscoverShortcuts'
import { GenreField, MoodField, MoreFields, RatingField, RuntimeField, YearField } from './ui/FilterFields'
import { BottomSheet, SheetSection } from '@/shared/ui/BottomSheet'

type PanelKey = 'genre' | 'mood' | 'year' | 'rating' | 'runtime' | 'more'
const panelKeys: PanelKey[] = ['genre', 'mood', 'year', 'rating', 'runtime', 'more']

/**
 * "Ne izlemek istiyorsun?" — editorial discovery. The URL is the only filter state:
 * refresh/share/back-forward all work, and invalid values are dropped by the parser.
 */
export function DiscoverPage() {
  const [params, setParams] = useSearchParams()
  const filters = useMemo(() => parseFilters(params), [params])
  const results = useCatalogResults(filters)
  const facets = useQuery({ queryKey: catalogKeys.facets, queryFn: ({ signal }) => fetchFacets(signal), staleTime: 10 * 60_000 })
  const initialPanel = panelKeys.find((k) => k === params.get('panel'))
  const [panel, setPanel] = useState<PanelKey | null>(initialPanel ?? null)
  const [sheetOpen, setSheetOpen] = useState(false)

  const update = useCallback((patch: FilterPatch) => setParams(patchedSearchParams(patch), { preventScrollReset: true }), [setParams])
  const reset = () => {
    const { q } = parseFilters(liveSearchParams())
    setParams(toSearchParams({ ...emptyFilters, ...(q ? { q } : {}) }))
  }
  const toggle = (key: PanelKey) => (open: boolean) => setPanel(open ? key : null)
  const closeSheet = useCallback(() => setSheetOpen(false), [])

  const genreName = (slug: string) => facets.data?.genres.find((g) => g.value === slug)?.label ?? slug
  const chips = activeChips(filters, genreName, results.person?.name, update)
  const sortOptions = (['popular', 'rating', 'newest'] as SortKey[])
    .concat(filters.q ? ['relevance'] : [])
    .concat(results.signedIn ? ['match'] : [])
  // Show what the server actually applied (e.g. a preset's order), not just what the URL says.
  const applied = sortKeyFromApi(results.appliedSort)
  const effectiveSort: SortKey = applied && sortOptions.includes(applied) ? applied : filters.q ? 'relevance' : 'popular'

  const fields = {
    genre: <GenreField filters={filters} facets={facets.data} update={update} />,
    mood: <MoodField filters={filters} facets={facets.data} update={update} />,
    year: <YearField filters={filters} update={update} />,
    rating: <RatingField filters={filters} update={update} />,
    runtime: <RuntimeField filters={filters} update={update} />,
    more: <MoreFields filters={filters} facets={facets.data} update={update} />,
  }

  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <header className="animate-rise-in">
        <p className="text-eyebrow font-medium text-fg-muted uppercase">Keşfet</p>
        <h1 className="mt-4 font-display text-display font-semibold text-fg">
          Ne izlemek <em className="font-medium text-emphasis">istiyorsun?</em>
        </h1>
        <p className="mt-4 max-w-xl text-[16px] text-fg-muted">Tür, dönem ya da ruh hali seç; gerisini katalogdan getirelim.</p>
      </header>

      <div className="mt-8">
        <DiscoverShortcuts active={filters.collection} signedIn={results.signedIn} onSelect={(collection) => update({ collection })} />
      </div>

      <div className="mt-5 flex flex-wrap items-center gap-2.5">
        {/* Phones: the type switch takes the first row; "Filtreler" and the sort share the second instead of the sort wrapping alone. */}
        <SegmentedControl
          label="Yapım türü"
          value={filters.type}
          options={typeOptions}
          onChange={(type) => update({ type })}
          className="max-sm:w-full max-sm:[&>button]:flex-1"
        />

        <div className="hidden flex-wrap items-center gap-2.5 lg:flex">
          <Popover label={filters.genres.length ? `Tür · ${filters.genres.length}` : 'Tür'} active={filters.genres.length > 0} open={panel === 'genre'} onOpenChange={toggle('genre')} panelClassName="w-[26rem]">
            {fields.genre}
          </Popover>
          <Popover label={filters.mood ? moods.find((m) => m.key === filters.mood)?.label : 'Ruh hali'} active={Boolean(filters.mood)} open={panel === 'mood'} onOpenChange={toggle('mood')}>
            {fields.mood}
          </Popover>
          <Popover label={yearLabel(filters) ?? 'Yıl'} active={Boolean(yearLabel(filters))} open={panel === 'year'} onOpenChange={toggle('year')}>
            {fields.year}
          </Popover>
          <Popover label={filters.rating !== undefined ? `★ ${filters.rating}+` : 'Puan'} active={filters.rating !== undefined} open={panel === 'rating'} onOpenChange={toggle('rating')}>
            {fields.rating}
          </Popover>
          <Popover label={runtimeLabel(filters) ?? 'Süre'} active={Boolean(runtimeLabel(filters))} open={panel === 'runtime'} onOpenChange={toggle('runtime')}>
            {fields.runtime}
          </Popover>
          <Popover label="Daha fazla" active={Boolean(filters.lang || filters.country)} open={panel === 'more'} onOpenChange={toggle('more')} panelClassName="w-[28rem]">
            {fields.more}
          </Popover>
        </div>

        <button
          type="button"
          onClick={() => setSheetOpen(true)}
          className="inline-flex h-10 items-center gap-2 rounded-full border border-line bg-surface/60 px-4 text-[13.5px] text-fg lg:hidden"
        >
          <SlidersHorizontal aria-hidden className="size-4" />
          Filtreler{activeFilterCount(filters) > 0 && ` · ${activeFilterCount(filters)}`}
        </button>

        <label className="ml-auto inline-flex items-center gap-2 text-[13px] text-fg-muted">
          <span className="max-sm:sr-only">Sırala</span>
          <Select
            value={effectiveSort}
            onChange={(e) => update({ sort: e.target.value as SortKey })}
            className="h-10 rounded-full border border-line bg-surface/60 px-3.5 text-[13.5px] text-fg focus:border-fg-muted focus:outline-none"
          >
            {sortOptions.map((s) => (
              <option key={s} value={s}>{sortLabels[s]}</option>
            ))}
          </Select>
        </label>
      </div>

      {chips.length > 0 && (
        <div className="mt-4 flex flex-wrap items-center gap-2" aria-label="Uygulanan filtreler">
          {chips.map((chip) => (
            <button
              key={chip.key}
              type="button"
              onClick={chip.remove}
              className="inline-flex animate-fade-in items-center gap-1.5 rounded-full bg-overlay-active px-3 py-1.5 text-[12.5px] text-fg hover:bg-overlay-hover"
              aria-label={`${chip.label} filtresini kaldır`}
            >
              {chip.label}
              <X aria-hidden className="size-3.5 text-fg-muted" />
            </button>
          ))}
          <button type="button" onClick={reset} className="px-2 text-[12.5px] text-fg-muted underline-offset-4 hover:text-fg hover:underline">
            Tümünü temizle
          </button>
        </div>
      )}

      <div className="mt-8 mb-5 flex items-baseline justify-between gap-4">
        <p className="text-[14px] text-fg-muted" aria-live="polite">
          {results.query.isPending ? 'Yükleniyor…' : `${new Intl.NumberFormat('tr-TR').format(results.total)} yapım`}
          {results.personalized && <span className="text-fg"> · senin zevkine göre sıralandı</span>}
        </p>
      </div>

      <ResultsGrid results={results} onReset={reset} />

      <BottomSheet open={sheetOpen} onClose={closeSheet} total={results.total}>
        <SheetSection title="Tür">{fields.genre}</SheetSection>
        <SheetSection title="Ruh hali">{fields.mood}</SheetSection>
        <SheetSection title="Yıl">{fields.year}</SheetSection>
        <SheetSection title="Puan">{fields.rating}</SheetSection>
        <SheetSection title="Süre">{fields.runtime}</SheetSection>
        <SheetSection title="Daha fazla">{fields.more}</SheetSection>
      </BottomSheet>
    </div>
  )
}

const typeOptions: { value: TypeFilter; label: string }[] = [
  { value: 'all', label: 'Tümü' },
  { value: 'movie', label: 'Film' },
  { value: 'tv', label: 'Dizi' },
]

function activeChips(f: CatalogFilters, genreName: (slug: string) => string, personName: string | undefined, update: (patch: FilterPatch) => void) {
  const chips: { key: string; label: string; remove: () => void }[] = []
  if (f.q) chips.push({ key: 'q', label: `“${f.q}”`, remove: () => update({ q: undefined }) })
  if (f.person) chips.push({ key: 'person', label: `Kişi: ${personName ?? '…'}`, remove: () => update({ person: undefined }) })
  f.genres.forEach((g) => chips.push({ key: `g-${g}`, label: genreName(g), remove: () => update({ genres: f.genres.filter((x) => x !== g) }) }))
  if (f.mood) chips.push({ key: 'mood', label: `Ruh hali: ${moods.find((m) => m.key === f.mood)?.label}`, remove: () => update({ mood: undefined }) })
  const year = yearLabel(f)
  if (year) chips.push({ key: 'year', label: year, remove: () => update({ yearFrom: undefined, yearTo: undefined }) })
  if (f.rating !== undefined) chips.push({ key: 'rating', label: `★ ${f.rating}+`, remove: () => update({ rating: undefined }) })
  const runtime = runtimeLabel(f)
  if (runtime) chips.push({ key: 'runtime', label: runtime, remove: () => update({ runtimeMin: undefined, runtimeMax: undefined }) })
  if (f.lang) chips.push({ key: 'lang', label: languageLabel(f.lang), remove: () => update({ lang: undefined }) })
  if (f.country) chips.push({ key: 'country', label: countryLabel(f.country), remove: () => update({ country: undefined }) })
  return chips
}
