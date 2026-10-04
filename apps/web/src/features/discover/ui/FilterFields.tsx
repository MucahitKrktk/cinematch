import { moods } from '@/entities/mood/moods'
import type { CatalogFacets } from '@/features/catalog/api/catalogApi'
import type { CatalogFilters, FilterPatch } from '@/features/catalog/model/filters'
import { cn } from '@/shared/lib/cn'
import { Select } from '@/shared/ui/Select'
import { MOOD_GENRES, countryLabel, languageLabel } from '../model/labels'

/* Filter fields shared by the desktop popovers and the mobile sheet (one implementation). */

type Update = (patch: FilterPatch) => void

export function Choice({ selected, onClick, children }: { selected: boolean; onClick: () => void; children: React.ReactNode }) {
  return (
    <button
      type="button"
      aria-pressed={selected}
      onClick={onClick}
      className={cn(
        'rounded-full border px-3.5 py-1.5 text-[13px] transition-[background-color,border-color,color] duration-(--motion-fast) ease-standard',
        selected ? 'border-cream/60 bg-cream/15 text-fg' : 'border-line text-fg-muted hover:border-line-strong hover:text-fg',
      )}
    >
      {children}
    </button>
  )
}

export function GenreField({ filters, facets, update }: { filters: CatalogFilters; facets: CatalogFacets | undefined; update: Update }) {
  const toggle = (slug: string) =>
    update({ genres: filters.genres.includes(slug) ? filters.genres.filter((g) => g !== slug) : [...filters.genres, slug].slice(0, 5) })
  return (
    <div className="flex flex-wrap gap-2">
      {(facets?.genres ?? []).map((g) => (
        <Choice key={g.value} selected={filters.genres.includes(g.value)} onClick={() => toggle(g.value)}>
          {g.label}
        </Choice>
      ))}
      {filters.genres.length > 1 && <p className="w-full pt-1 text-[12px] text-fg-subtle">Seçtiğin türlerin hepsini taşıyan yapımlar.</p>}
    </div>
  )
}

export function MoodField({ filters, facets, update }: { filters: CatalogFilters; facets: CatalogFacets | undefined; update: Update }) {
  const genreName = (slug: string) => facets?.genres.find((g) => g.value === slug)?.label ?? slug
  const selected = moods.find((m) => m.key === filters.mood)
  return (
    <div>
      <div className="flex flex-wrap gap-2">
        {moods.map((m) => (
          <Choice key={m.key} selected={filters.mood === m.key} onClick={() => update({ mood: filters.mood === m.key ? undefined : m.key })}>
            {m.label}
          </Choice>
        ))}
      </div>
      {selected && (
        <p className="mt-3 text-[12px] text-fg-subtle">
          {selected.label}: {MOOD_GENRES[selected.key].map(genreName).join(', ')} türlerinden biri.
        </p>
      )}
    </div>
  )
}

const decades = [
  { label: '2020’ler', from: 2020, to: undefined },
  { label: '2010’lar', from: 2010, to: 2019 },
  { label: '2000’ler', from: 2000, to: 2009 },
  { label: '1990’lar', from: 1990, to: 1999 },
  { label: 'Klasikler', from: undefined, to: 1989 },
] as const

export function YearField({ filters, update }: { filters: CatalogFilters; update: Update }) {
  const input = 'h-10 w-full rounded-control border border-line bg-surface px-3 text-[14px] text-fg placeholder:text-fg-subtle focus:border-fg-muted focus:outline-none'
  const parse = (value: string) => (/^\d{4}$/.test(value) ? Number(value) : undefined)
  return (
    <div className="space-y-3">
      <div className="flex flex-wrap gap-2">
        {decades.map((d) => {
          const selected = filters.yearFrom === d.from && filters.yearTo === d.to
          return (
            <Choice key={d.label} selected={selected} onClick={() => update(selected ? { yearFrom: undefined, yearTo: undefined } : { yearFrom: d.from, yearTo: d.to })}>
              {d.label}
            </Choice>
          )
        })}
      </div>
      <div className="flex items-center gap-2">
        <label className="flex-1">
          <span className="sr-only">Başlangıç yılı</span>
          <input key={`from-${filters.yearFrom}`} defaultValue={filters.yearFrom ?? ''} inputMode="numeric" placeholder="1995" className={input}
            onBlur={(e) => update({ yearFrom: parse(e.target.value) })} onKeyDown={(e) => e.key === 'Enter' && update({ yearFrom: parse(e.currentTarget.value) })} />
        </label>
        <span className="text-fg-subtle">–</span>
        <label className="flex-1">
          <span className="sr-only">Bitiş yılı</span>
          <input key={`to-${filters.yearTo}`} defaultValue={filters.yearTo ?? ''} inputMode="numeric" placeholder="2024" className={input}
            onBlur={(e) => update({ yearTo: parse(e.target.value) })} onKeyDown={(e) => e.key === 'Enter' && update({ yearTo: parse(e.currentTarget.value) })} />
        </label>
      </div>
    </div>
  )
}

const ratings = [6, 7, 7.5, 8]

export function RatingField({ filters, update }: { filters: CatalogFilters; update: Update }) {
  return (
    <div className="flex flex-wrap gap-2">
      <Choice selected={filters.rating === undefined} onClick={() => update({ rating: undefined })}>Tümü</Choice>
      {ratings.map((r) => (
        <Choice key={r} selected={filters.rating === r} onClick={() => update({ rating: filters.rating === r ? undefined : r })}>
          ★ {r.toFixed(r % 1 ? 1 : 0)}+
        </Choice>
      ))}
    </div>
  )
}

const runtimes = [
  { label: '90 dk altı', min: undefined, max: 90 },
  { label: '90–120 dk', min: 90, max: 120 },
  { label: '2–2,5 saat', min: 120, max: 150 },
  { label: '2,5 saat+', min: 150, max: undefined },
] as const

export function RuntimeField({ filters, update }: { filters: CatalogFilters; update: Update }) {
  return (
    <div className="flex flex-wrap gap-2">
      <Choice selected={filters.runtimeMin === undefined && filters.runtimeMax === undefined} onClick={() => update({ runtimeMin: undefined, runtimeMax: undefined })}>
        Tümü
      </Choice>
      {runtimes.map((r) => {
        const selected = filters.runtimeMin === r.min && filters.runtimeMax === r.max
        return (
          <Choice key={r.label} selected={selected} onClick={() => update(selected ? { runtimeMin: undefined, runtimeMax: undefined } : { runtimeMin: r.min, runtimeMax: r.max })}>
            {r.label}
          </Choice>
        )
      })}
    </div>
  )
}

export function MoreFields({ filters, facets, update }: { filters: CatalogFilters; facets: CatalogFacets | undefined; update: Update }) {
  const select = 'h-10 w-full rounded-control border border-line bg-surface px-3 text-[14px] text-fg focus:border-fg-muted focus:outline-none'
  return (
    <div className="grid gap-4 sm:grid-cols-2">
      <label className="block">
        <span className="text-[12px] font-medium tracking-[0.12em] text-fg-subtle uppercase">Orijinal dil</span>
        <Select wrapperClassName="mt-2 flex w-full" className={select} value={filters.lang ?? ''} onChange={(e) => update({ lang: e.target.value || undefined })}>
          <option value="">Tümü</option>
          {(facets?.languages ?? []).map((l) => (
            <option key={l.value} value={l.value}>{languageLabel(l.value)} ({l.count})</option>
          ))}
        </Select>
      </label>
      <label className="block">
        <span className="text-[12px] font-medium tracking-[0.12em] text-fg-subtle uppercase">Ülke</span>
        <Select wrapperClassName="mt-2 flex w-full" className={select} value={filters.country ?? ''} onChange={(e) => update({ country: e.target.value || undefined })}>
          <option value="">Tümü</option>
          {(facets?.countries ?? []).map((c) => (
            <option key={c.value} value={c.value}>{countryLabel(c.value)} ({c.count})</option>
          ))}
        </Select>
      </label>
      {(facets?.languages.length ?? 0) === 0 && (facets?.countries.length ?? 0) === 0 && (
        <p className="text-[12.5px] text-fg-subtle sm:col-span-2">Dil ve ülke bilgisi katalog zenginleştikçe burada görünecek.</p>
      )}
    </div>
  )
}
