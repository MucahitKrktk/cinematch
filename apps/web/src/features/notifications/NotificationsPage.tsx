import { useQuery, useQueryClient } from '@tanstack/react-query'
import { BellOff } from 'lucide-react'
import { useEffect } from 'react'
import { Link } from 'react-router'
import { initials } from '@/features/auth/model/initials'
import { useViewerKey } from '@/features/auth/model/useSession'
import { activityKeys, fetchNotifications, markNotificationsSeen, type Notification } from '@/features/social/api/activityApi'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { timeAgo } from '@/shared/lib/relativeTime'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { ErrorState } from '@/shared/ui/ErrorState'
import { Skeleton } from '@/shared/ui/Skeleton'

/**
 * Bildirimler: who started following you and what the people you follow reviewed. Opening the page marks everything as
 * read on the server; the rows that were new keep their mark until you leave, so you can still see what changed.
 */
export function NotificationsPage() {
  const viewer = useViewerKey()
  const queryClient = useQueryClient()
  const query = useQuery({
    queryKey: activityKeys.notifications(viewer),
    queryFn: ({ signal }) => fetchNotifications(signal),
    staleTime: 0,
  })

  const unread = query.data?.unreadCount ?? 0
  useEffect(() => {
    if (unread === 0) return
    void markNotificationsSeen()
      .then(() => queryClient.setQueryData(activityKeys.unread(viewer), { unreadCount: 0 }))
      .catch(() => undefined) // the next visit marks them again
  }, [unread, viewer, queryClient])

  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <header className="animate-rise-in">
        <p className="text-eyebrow font-medium text-fg-muted uppercase">Bildirimler</p>
        <h1 className="mt-4 font-display text-display font-semibold text-fg">
          Senden sonra <em className="font-medium text-emphasis">neler oldu?</em>
        </h1>
        <p className="mt-4 max-w-xl text-[16px] text-fg-muted">Seni takip etmeye başlayanlar ve takip ettiklerinin yeni yorumları.</p>
      </header>

      <div className="mt-9 max-w-3xl">
        {query.isPending ? (
          <div className="space-y-2.5" aria-busy="true" aria-label="Yükleniyor">
            {Array.from({ length: 5 }, (_, i) => <Skeleton key={i} className="h-[4.4rem]" />)}
          </div>
        ) : query.isError ? (
          <ErrorState title="Bildirimler şu an yüklenemedi." description="Bağlantını kontrol edip tekrar dene." onRetry={() => void query.refetch()} />
        ) : query.data.items.length === 0 ? (
          <div className="flex flex-col items-center rounded-card border border-dashed border-line-strong px-6 py-14 text-center">
            <BellOff aria-hidden className="size-7 text-fg-subtle" strokeWidth={1.5} />
            <p className="mt-5 font-display text-[1.8rem] leading-tight font-semibold text-fg">Henüz bir bildirim yok.</p>
            <p className="mt-2 max-w-md text-[14.5px] text-fg-muted">Zevkine güvendiğin üyeleri takip et; yeni yorum yazdıklarında burada görürsün.</p>
            <Link to={routes.following} className={buttonVariants({ variant: 'primary', className: 'mt-6' })}>Üye bul</Link>
          </div>
        ) : (
          <ul className="space-y-2.5">
            {query.data.items.map((item) => (
              <NotificationRow key={`${item.kind}-${item.actor.id}-${item.media?.id ?? ''}-${item.occurredAtUtc}`} item={item} />
            ))}
          </ul>
        )}
      </div>
    </div>
  )
}

function NotificationRow({ item }: { item: Notification }) {
  const actor = (
    <Link to={routes.user(item.actor.id)} className="font-medium text-fg hover:underline">{item.actor.displayName}</Link>
  )
  return (
    <li className={cn('flex items-center gap-4 rounded-card border p-4', item.isUnread ? 'border-line-strong bg-surface' : 'border-line bg-surface/50')} data-testid="notification">
      <span aria-hidden className="grid size-11 shrink-0 place-items-center rounded-full border border-line-strong bg-surface-raised font-display text-[1.05rem] font-semibold text-fg">
        {initials(item.actor.displayName)}
      </span>
      <div className="min-w-0 flex-1">
        <p className="text-[14.5px] leading-snug text-fg-muted">
          {item.kind === 'FolloweeReview' && item.media ? (
            <>
              {actor}, <Link to={`${routes.media(item.media)}#detail-audience`} className="font-medium text-fg hover:underline">{item.media.title}</Link> için yorum yazdı.
            </>
          ) : (
            <>{actor} seni takip etmeye başladı.</>
          )}
        </p>
        <p className="mt-0.5 text-[12.5px] text-fg-subtle">{timeAgo(item.occurredAtUtc)}</p>
      </div>
      {item.isUnread && (
        <span className="shrink-0 rounded-full bg-cream px-2 py-0.5 text-[11px] font-semibold text-cream-fg">Yeni</span>
      )}
    </li>
  )
}
