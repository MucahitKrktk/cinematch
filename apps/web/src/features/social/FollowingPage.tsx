import { Search, UsersRound, X } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useSearchParams } from 'react-router'
import { useDebouncedValue } from '@/shared/lib/useDebouncedValue'
import { cn } from '@/shared/lib/cn'
import { Button } from '@/shared/ui/Button'
import { ErrorState } from '@/shared/ui/ErrorState'
import { Skeleton } from '@/shared/ui/Skeleton'
import { MIN_QUERY } from './api/socialApi'
import { useFollowing, useUserSearch } from './hooks/useSocial'
import { FeedSection } from './ui/FeedSection'
import { UserRow } from './ui/UserRow'

const list = 'grid grid-cols-1 gap-2.5 xl:grid-cols-2 xl:gap-x-3.5'

/**
 * "Takip Ettiklerim": find members by name and keep the ones whose taste you trust. A quiet companion to deciding
 * what to watch: the only "feed" is the reviews those members wrote; no messages. The search query lives in the URL.
 */
export function FollowingPage() {
  const [params, setParams] = useSearchParams()
  const [text, setText] = useState(params.get('q') ?? '')
  const q = useDebouncedValue(text.trim(), 250)
  const following = useFollowing()
  const first = following.data?.pages[0]

  useEffect(() => {
    setParams(q ? { q } : {}, { replace: true, preventScrollReset: true })
  }, [q, setParams])

  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <header className="animate-rise-in">
        <p className="text-eyebrow font-medium text-fg-muted uppercase">Takip Ettiklerim</p>
        <h1 className="mt-4 font-display text-display font-semibold text-fg">
          Zevkine <em className="font-medium text-emphasis">yakın insanlar</em>
        </h1>
        <p className="mt-4 max-w-xl text-[16px] text-fg-muted">Zevkine güvendiğin üyeleri takip et; profillerindeki tür özetleri yeni bir akşam için fikir versin.</p>
        {first && (
          <p className="mt-5 text-[14px] text-fg-muted">
            <span className="font-display text-[1.3rem] font-semibold text-fg tabular-nums">{first.followingCount}</span> takip ettiğin
            <span aria-hidden> · </span>
            <span className="font-display text-[1.3rem] font-semibold text-fg tabular-nums">{first.followerCount}</span> takipçin
          </p>
        )}
      </header>

      <section aria-labelledby="people-search" className="mt-9 max-w-3xl">
        <h2 id="people-search" className="sr-only">Kullanıcı ara</h2>
        <div className="relative">
          <Search aria-hidden className="pointer-events-none absolute top-1/2 left-4 size-[18px] -translate-y-1/2 text-fg-subtle" />
          <input
            type="search"
            value={text}
            onChange={(e) => setText(e.target.value)}
            maxLength={50}
            placeholder="İsimle üye ara"
            aria-label="İsimle üye ara"
            autoComplete="off"
            className="h-12 w-full rounded-full border border-line bg-surface/70 pr-11 pl-11 text-[15px] text-fg backdrop-blur-md placeholder:text-fg-subtle hover:border-line-strong focus:border-fg-muted focus:bg-surface focus:outline-none [&::-webkit-search-cancel-button]:hidden"
          />
          {text && (
            <button type="button" onClick={() => setText('')} aria-label="Aramayı temizle" className="absolute top-1/2 right-2 grid size-8 -translate-y-1/2 place-items-center rounded-full text-fg-muted hover:bg-overlay-hover hover:text-fg">
              <X aria-hidden className="size-4" />
            </button>
          )}
        </div>
      </section>

      {text.trim().length > 0 ? (
        <SearchResults q={q} typed={text.trim()} />
      ) : (
        <>
          <FeedSection />
          <FollowedList query={following} />
        </>
      )}
    </div>
  )
}

function SearchResults({ q, typed }: { q: string; typed: string }) {
  const search = useUserSearch(q)
  const items = search.data?.pages.flatMap((p) => p.items) ?? []

  let body
  if (typed.length < MIN_QUERY) body = <p className="text-[14px] text-fg-muted">En az {MIN_QUERY} harf yaz.</p>
  else if (search.isPending) body = <RowsSkeleton count={4} />
  else if (search.isError && items.length === 0) body = <ErrorState title="Arama şu an yapılamadı." description="Bağlantını kontrol edip tekrar dene." onRetry={() => void search.refetch()} />
  else if (items.length === 0) body = <p className="rounded-card border border-dashed border-line-strong px-5 py-8 text-center text-[14.5px] text-fg-muted">“{q}” adında bir üye bulamadık.</p>
  else
    body = (
      <>
        <ul className={cn(list, 'transition-opacity duration-(--motion-base)', search.isPlaceholderData && 'opacity-55')} aria-busy={search.isFetching}>
          {items.map((user) => <UserRow key={user.id} user={user} />)}
        </ul>
        <More query={search} />
      </>
    )

  return (
    <section aria-labelledby="search-results" className="mt-8">
      <h2 id="search-results" className="text-section font-semibold text-fg">Arama sonuçları</h2>
      <div className="mt-4">{body}</div>
    </section>
  )
}

function FollowedList({ query }: { query: ReturnType<typeof useFollowing> }) {
  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  return (
    <section aria-labelledby="followed" className="mt-10">
      <h2 id="followed" className="text-section font-semibold text-fg">Takip ettiklerin</h2>
      <div className="mt-4">
        {query.isPending ? (
          <RowsSkeleton count={6} />
        ) : query.isError && items.length === 0 ? (
          <ErrorState title="Takip ettiklerin şu an yüklenemedi." description="Bağlantını kontrol edip tekrar dene." onRetry={() => void query.refetch()} />
        ) : items.length === 0 ? (
          <div className="flex flex-col items-center rounded-card border border-dashed border-line-strong px-6 py-14 text-center">
            <UsersRound aria-hidden className="size-7 text-fg-subtle" strokeWidth={1.5} />
            <p className="mt-5 font-display text-[1.8rem] leading-tight font-semibold text-fg">Henüz kimseyi takip etmiyorsun.</p>
            <p className="mt-2 max-w-md text-[14.5px] text-fg-muted">Yukarıdan isimle ara; zevkine yakın bulduğun üyeleri takip et, profillerinden yeni fikirler edin.</p>
          </div>
        ) : (
          <>
            <ul className={list}>{items.map((user) => <UserRow key={user.id} user={user} />)}</ul>
            <More query={query} />
          </>
        )}
      </div>
    </section>
  )
}

function More({ query }: { query: { hasNextPage: boolean; isFetchingNextPage: boolean; fetchNextPage: () => Promise<unknown> } }) {
  if (!query.hasNextPage) return null
  return (
    <div className="mt-8 flex justify-center">
      <Button variant="secondary" className="border-line-strong bg-surface text-fg" disabled={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
        {query.isFetchingNextPage ? 'Yükleniyor…' : 'Daha fazla göster'}
      </Button>
    </div>
  )
}

function RowsSkeleton({ count }: { count: number }) {
  return (
    <div className={list} aria-busy="true" aria-label="Yükleniyor">
      {Array.from({ length: count }, (_, i) => <Skeleton key={i} className="h-[4.4rem] sm:h-[4.9rem]" />)}
    </div>
  )
}

