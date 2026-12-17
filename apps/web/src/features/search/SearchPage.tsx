import { routes } from '@/shared/config/routes'
import { useQuery } from '@tanstack/react-query'
import { Search } from 'lucide-react'
import { useEffect, useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { initials } from '@/features/auth/model/initials'
import { useViewerKey } from '@/features/auth/model/useSession'
import { catalogKeys, fetchSearch } from '@/features/catalog/api/catalogApi'
import { useCatalogResults } from '@/features/catalog/hooks/useCatalogResults'
import { applyPatch, parseFilters, toSearchParams } from '@/features/catalog/model/filters'
import { ResultsGrid } from '@/features/catalog/ui/ResultsGrid'
import { useDebouncedValue } from '@/shared/lib/useDebouncedValue'
import { Artwork } from '@/shared/ui/Artwork'
import { addRecentSearch } from './model/recentSearches'

/** Full results for a query: people first (compact), then titles by relevance. Same API as the palette. */
export function SearchPage() {
  const [params, setParams] = useSearchParams()
  const filters = useMemo(() => parseFilters(params), [params])
  const viewer = useViewerKey()
  const [text, setText] = useState(filters.q ?? '')
  const debounced = useDebouncedValue(text.trim(), 350)

  // Typing updates the URL (replace: one history entry per search, not per keystroke).
  useEffect(() => {
    if ((filters.q ?? '') === debounced) return
    setParams(toSearchParams(applyPatch(filters, { q: debounced || undefined })), { replace: true })
    if (debounced.length >= 2) addRecentSearch(viewer, debounced)
  }, [debounced, filters, setParams, viewer])

  const q = filters.q ?? ''
  const people = useQuery({ queryKey: catalogKeys.search(q, viewer), queryFn: ({ signal }) => fetchSearch(q, signal), enabled: q.length >= 2, staleTime: 60_000 })
  const results = useCatalogResults(filters)

  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <h1 className="text-eyebrow font-medium text-fg-muted uppercase">Arama</h1>
      <label className="relative mt-5 block max-w-2xl">
        <span className="sr-only">Film, dizi, oyuncu veya yönetmen ara</span>
        <Search aria-hidden className="pointer-events-none absolute top-1/2 left-5 size-5 -translate-y-1/2 text-fg-subtle" />
        <input
          value={text}
          onChange={(e) => setText(e.target.value)}
          placeholder="Film, dizi, oyuncu, yönetmen ara..."
          className="h-14 w-full rounded-full border border-line-strong bg-surface/70 pr-6 pl-13 text-[17px] text-fg backdrop-blur-md placeholder:text-fg-subtle focus:border-fg-muted focus:outline-none"
        />
      </label>

      {q.length < 2 ? (
        <p className="mt-10 max-w-md text-[15px] text-fg-muted">
          Aramaya başlamak için en az iki harf yaz ya da{' '}
          <Link to="/discover" className="text-fg underline-offset-4 hover:underline">Keşfet</Link>’e göz at.
        </p>
      ) : (
        <>
          {(people.data?.people.length ?? 0) > 0 && (
            <section aria-labelledby="search-people" className="mt-10">
              <h2 id="search-people" className="text-section font-semibold text-fg">Kişiler</h2>
              <ul className="mt-4 flex flex-wrap gap-3">
                {people.data?.people.map((p) => (
                  <li key={p.id}>
                    <Link to={routes.person(p.id)} className="flex items-center gap-3 rounded-full border border-line bg-surface/60 py-1.5 pr-5 pl-1.5 transition-colors duration-(--motion-fast) hover:border-line-strong">
                      {p.profileUrl ? (
                        <Artwork src={p.profileUrl} alt="" className="size-10 rounded-full object-top" />
                      ) : (
                        <span className="grid size-10 place-items-center rounded-full bg-surface-raised font-display text-[15px] text-fg-muted">{initials(p.name)}</span>
                      )}
                      <span>
                        <span className="block text-[14.5px] font-medium text-fg">{p.name}</span>
                        <span className="block text-[12px] text-fg-muted">{p.knownFor.join(', ')}</span>
                      </span>
                    </Link>
                  </li>
                ))}
              </ul>
            </section>
          )}

          <section aria-labelledby="search-titles" className="mt-10">
            <div className="mb-5 flex items-baseline justify-between">
              <h2 id="search-titles" className="text-section font-semibold text-fg">Filmler ve Diziler</h2>
              {!results.query.isPending && <p className="text-[14px] text-fg-muted">{new Intl.NumberFormat('tr-TR').format(results.total)} sonuç</p>}
            </div>
            {results.total === 0 && !results.query.isPending && (people.data?.people.length ?? 0) > 0 ? (
              <p className="text-[14.5px] text-fg-muted">Bu isimle eşleşen bir başlık yok. Yukarıdan bir kişiyi seçerek yapımlarını görebilirsin.</p>
            ) : (
              <ResultsGrid results={results} emptyTitle={`“${q}” için bir şey bulamadık.`} />
            )}
          </section>
        </>
      )}
    </div>
  )
}
