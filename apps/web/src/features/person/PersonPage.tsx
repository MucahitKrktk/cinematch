import { useQuery } from '@tanstack/react-query'
import { ChevronLeft, SlidersHorizontal } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { initials } from '@/features/auth/model/initials'
import { useCatalogResults } from '@/features/catalog/hooks/useCatalogResults'
import { ResultsGrid } from '@/features/catalog/ui/ResultsGrid'
import { ApiError } from '@/shared/api/httpClient'
import { routes } from '@/shared/config/routes'
import { Artwork } from '@/shared/ui/Artwork'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ErrorState } from '@/shared/ui/ErrorState'
import { SectionHeader } from '@/shared/ui/SectionHeader'
import { Skeleton } from '@/shared/ui/Skeleton'
import { fetchPerson, personKeys, type Person } from './personApi'
import { lifeLine, rolesLine } from './personFormat'

const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

/** A cast or crew member: portrait, who they are, biography, and their titles in the catalog. */
export function PersonPage() {
  const { personId = '' } = useParams()
  const navigate = useNavigate()
  const valid = uuid.test(personId)
  const query = useQuery({
    queryKey: personKeys.detail(personId),
    queryFn: ({ signal }) => fetchPerson(personId, signal),
    enabled: valid,
    staleTime: 10 * 60 * 1000,
    retry: (count, error) => !(error instanceof ApiError && error.status === 404) && count < 2,
  })
  const missing = !valid || (query.error instanceof ApiError && query.error.status === 404)

  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <button type="button" onClick={() => void navigate(-1)} className="inline-flex items-center gap-1 rounded-md text-[13.5px] text-fg-muted hover:text-fg">
        <ChevronLeft aria-hidden className="size-4" /> Geri
      </button>
      {missing ? (
        <div className="mt-8 flex flex-col items-center rounded-card border border-dashed border-line-strong px-6 py-14 text-center">
          <p className="font-display text-[1.44rem] leading-tight font-semibold text-fg">Bu kişi bulunamadı.</p>
          <Link to={routes.discover} className={buttonVariants({ variant: 'ghost', size: 'sm', className: 'mt-5' })}>Keşfet’e dön</Link>
        </div>
      ) : query.isPending ? (
        <PersonSkeleton />
      ) : query.isError ? (
        <div className="mt-8">
          <ErrorState title="Bu sayfa şu an yüklenemedi." description="Bağlantını kontrol edip tekrar dene." onRetry={() => void query.refetch()} />
        </div>
      ) : (
        <PersonView person={query.data} />
      )}
    </div>
  )
}

function Portrait({ person }: { person: Person }) {
  const frame = 'aspect-[2/3] w-36 shrink-0 rounded-[14px] border border-line-strong shadow-lift sm:w-48 lg:w-56'
  return person.profileUrl ? (
    <Artwork src={person.profileUrl} alt={person.name} loading="eager" className={`${frame} object-top`} />
  ) : (
    <div aria-hidden className={`${frame} grid place-items-center bg-[radial-gradient(120%_90%_at_30%_20%,var(--surface-raised),var(--surface))]`}>
      <span className="font-display text-[2.72rem] font-semibold text-fg-subtle">{initials(person.name)}</span>
    </div>
  )
}

/** Long biographies start collapsed; the toggle only appears when there is more to read. */
const BIO_PREVIEW = 520

function Biography({ person }: { person: Person }) {
  const [expanded, setExpanded] = useState(false)
  if (!person.biography) {
    return (
      <p className="mt-5 max-w-prose text-[15px] leading-relaxed text-fg-muted">
        {person.profileComplete ? 'Bu kişi için henüz bir biyografi yok.' : 'Biyografi şu an alınamadı; yapımları aşağıda.'}
      </p>
    )
  }
  const long = person.biography.length > BIO_PREVIEW
  const text = long && !expanded ? `${person.biography.slice(0, BIO_PREVIEW).trimEnd()}…` : person.biography
  return (
    <div className="mt-5 max-w-prose">
      {person.biographyLanguage && person.biographyLanguage !== 'tr' && (
        <p className="mb-2 text-[12.5px] text-fg-subtle">Türkçe biyografi yok; özgün metin gösteriliyor.</p>
      )}
      <p className="text-[15.5px] leading-relaxed whitespace-pre-line text-fg" lang={person.biographyLanguage ?? undefined}>{text}</p>
      {long && (
        <button type="button" aria-expanded={expanded} onClick={() => setExpanded((v) => !v)} className="mt-2 rounded-md text-[14px] font-medium text-fg underline underline-offset-4 hover:text-emphasis">
          {expanded ? 'Daha az göster' : 'Devamını oku'}
        </button>
      )}
    </div>
  )
}

function PersonView({ person }: { person: Person }) {
  useEffect(() => {
    document.title = `${person.name} · CineMatch`
  }, [person.name])
  const results = useCatalogResults({ person: person.id, type: 'all', genres: [], sort: 'popular' })
  const life = lifeLine(person)
  const facts = [life, person.placeOfBirth].filter(Boolean)

  return (
    <>
      <header className="mt-6 flex animate-rise-in flex-col gap-6 sm:flex-row sm:gap-9">
        <Portrait person={person} />
        <div className="min-w-0 flex-1">
          {person.roles.length > 0 && <p className="text-eyebrow font-medium text-fg-muted uppercase">{rolesLine(person.roles)}</p>}
          <h1 className="mt-3 font-display text-display font-semibold break-words text-fg">{person.name}</h1>
          {facts.length > 0 && <p className="mt-3 text-[14px] text-fg-muted">{facts.join(' · ')}</p>}
          <Biography person={person} />
        </div>
      </header>

      <section aria-labelledby="person-titles" className="mt-14">
        <SectionHeader
          id="person-titles"
          title={person.titleCount > 0 ? `Yapımları · ${person.titleCount}` : 'Yapımları'}
          action={
            person.titleCount > 0 ? (
              <Link to={routes.personTitles(person.id)} className="inline-flex shrink-0 items-center gap-1.5 rounded-md pb-0.5 text-[13px] whitespace-nowrap text-fg-muted hover:text-fg">
                <SlidersHorizontal aria-hidden className="size-3.5" /> Keşfet’te filtrele
              </Link>
            ) : undefined
          }
        />
        <ResultsGrid results={results} emptyTitle="Katalogda bu kişinin yapımı yok." />
      </section>
    </>
  )
}

function PersonSkeleton() {
  return (
    <div className="mt-6 flex flex-col gap-6 sm:flex-row sm:gap-9" aria-busy="true" aria-label="Yükleniyor">
      <Skeleton className="aspect-[2/3] w-36 rounded-[14px] sm:w-48 lg:w-56" />
      <div className="flex-1 space-y-4">
        <Skeleton className="h-3.5 w-32" />
        <Skeleton className="h-12 w-72 max-w-full" />
        <Skeleton className="h-4 w-56" />
        <Skeleton className="h-24 w-full max-w-prose" />
      </div>
    </div>
  )
}
