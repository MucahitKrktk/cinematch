import { useInfiniteQuery } from '@tanstack/react-query'
import { Flag, Pencil } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import { PosterCard } from '@/entities/media/ui/PosterCard'
import { promptSignIn, signInReasons } from '@/features/auth/model/signInPrompt'
import { useSession, useViewerKey } from '@/features/auth/model/useSession'
import { ReportDialog } from '@/features/reviews/ui/ReportDialog'
import { routes } from '@/shared/config/routes'
import { timeAgo } from '@/shared/lib/relativeTime'
import { Button } from '@/shared/ui/Button'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ErrorState } from '@/shared/ui/ErrorState'
import { Skeleton } from '@/shared/ui/Skeleton'
import { fetchSharedList, listKeys } from './api/listsApi'
import { isNotFound } from './hooks/useLists'
import { countLabel } from './model/lists'

const grid = 'grid grid-cols-2 gap-x-3.5 gap-y-7 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 2xl:grid-cols-6'

/**
 * A list opened through its share link (`/liste/{id}`): readable without an account once its owner made it public.
 * Read-only; the owner gets a link to the editable page instead.
 */
export function SharedListPage() {
  const { listId = '' } = useParams()
  const viewer = useViewerKey()
  const signedIn = useSession().status === 'authenticated'
  const [reporting, setReporting] = useState(false)
  const query = useInfiniteQuery({
    queryKey: listKeys.shared(viewer, listId),
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => fetchSharedList(listId, pageParam, signal),
    getNextPageParam: (last) => (last.hasMore ? last.page + 1 : undefined),
    retry: (count, error) => !isNotFound(error) && count < 2,
    staleTime: 30_000,
  })
  const first = query.data?.pages[0]
  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  const name = first?.list.name

  useEffect(() => {
    if (name) document.title = `${name} · CineMatch`
  }, [name])

  if (query.isPending) {
    return (
      <div className="px-(--gutter) pt-10 pb-20" aria-busy="true" aria-label="Liste yükleniyor">
        <Skeleton className="h-3.5 w-40" />
        <Skeleton className="mt-5 h-12 w-80 max-w-full" />
        <div className={`${grid} mt-10`}>
          {Array.from({ length: 6 }, (_, i) => <Skeleton key={i} className="aspect-[2/3]" />)}
        </div>
      </div>
    )
  }
  if (!first) {
    return (
      <div className="px-(--gutter) pt-10 pb-20">
        {isNotFound(query.error) ? (
          <div className="flex flex-col items-center rounded-card border border-dashed border-line-strong px-6 py-14 text-center">
            <p className="font-display text-[1.44rem] leading-tight font-semibold text-fg">Bu liste görüntülenemiyor.</p>
            <p className="mt-2 max-w-md text-[14.5px] text-fg-muted">Silinmiş ya da sahibi paylaşımı kapatmış olabilir.</p>
            <Link to={routes.discover} className={buttonVariants({ variant: 'ghost', size: 'sm', className: 'mt-5' })}>Keşfet’e git</Link>
          </div>
        ) : (
          <ErrorState title="Liste şu an yüklenemedi." description="Bağlantını kontrol edip tekrar dene." onRetry={() => void query.refetch()} />
        )}
      </div>
    )
  }

  const { list, ownerId, ownerName, isOwner } = first
  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <header className="flex animate-rise-in flex-wrap items-end justify-between gap-x-6 gap-y-5">
        <div className="max-w-3xl min-w-0">
          <p className="text-eyebrow font-medium text-fg-muted uppercase">
            Paylaşılan liste · {countLabel(list.itemCount)}
            <span className="tracking-normal normal-case"> · {timeAgo(list.updatedAtUtc)} güncellendi</span>
          </p>
          <h1 className="mt-4 font-display text-display font-semibold break-words text-fg">{list.name}</h1>
          {list.description && <p className="mt-4 max-w-xl text-[16px] whitespace-pre-line text-fg-muted">{list.description}</p>}
          <p className="mt-4 text-[14px] text-fg-muted">
            Hazırlayan:{' '}
            {signedIn && !isOwner ? (
              <Link to={routes.user(ownerId)} className="font-medium text-fg hover:underline">{ownerName}</Link>
            ) : (
              <span className="font-medium text-fg">{isOwner ? 'sen' : ownerName}</span>
            )}
          </p>
          {!isOwner && (
            <button
              type="button"
              onClick={() => (signedIn ? setReporting(true) : promptSignIn(signInReasons.report))}
              className="mt-2 -ml-2.5 inline-flex items-center gap-1.5 rounded-full px-2.5 py-1.5 text-[13px] text-fg-subtle hover:bg-overlay-hover hover:text-fg-muted"
            >
              <Flag aria-hidden className="size-3.5" /> Listeyi bildir
            </button>
          )}
          {reporting && <ReportDialog open onClose={() => setReporting(false)} target={{ kind: 'list', userId: ownerId, listId: list.id }} />}
        </div>
        {isOwner ? (
          <Link to={routes.list(list.id)} className={buttonVariants({ variant: 'secondary', className: 'border-line-strong bg-surface text-fg' })}>
            <Pencil aria-hidden /> Listeyi düzenle
          </Link>
        ) : (
          !signedIn && <Link to={routes.register} className={buttonVariants({ variant: 'primary' })}>Kendi listeni oluştur</Link>
        )}
      </header>

      <div className="mt-10">
        {items.length === 0 ? (
          <p className="rounded-card border border-dashed border-line-strong px-6 py-12 text-center text-[14.5px] text-fg-muted">Bu listede henüz yapım yok.</p>
        ) : (
          <>
            <ul className={grid}>
              {items.map((item) => (
                <li key={item.media.id} className="animate-fade-in">
                  <PosterCard media={item.media} matchPercent={item.matchPercent} />
                </li>
              ))}
            </ul>
            {query.hasNextPage && (
              <div className="mt-10 flex justify-center">
                <Button variant="secondary" className="border-line-strong bg-surface text-fg" disabled={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
                  {query.isFetchingNextPage ? 'Yükleniyor…' : 'Daha fazla göster'}
                </Button>
              </div>
            )}
          </>
        )}
      </div>
    </div>
  )
}
