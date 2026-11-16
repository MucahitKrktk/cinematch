import { useQuery } from '@tanstack/react-query'
import { Bell } from 'lucide-react'
import { Link } from 'react-router'
import { useSession, useViewerKey } from '@/features/auth/model/useSession'
import { activityKeys, fetchUnreadCount, UNREAD_CAP } from '@/features/social/api/activityApi'
import { routes } from '@/shared/config/routes'

/** Members only: the bell with a count of what is new. The count is refreshed quietly while the tab is in use. */
export function NotificationBell() {
  const signedIn = useSession().status === 'authenticated'
  const viewer = useViewerKey()
  const { data } = useQuery({
    queryKey: activityKeys.unread(viewer),
    queryFn: ({ signal }) => fetchUnreadCount(signal),
    enabled: signedIn,
    staleTime: 60_000,
    refetchInterval: 120_000,
    refetchOnWindowFocus: true,
  })
  if (!signedIn) return null
  const unread = data?.unreadCount ?? 0
  const label = unread === 0 ? 'Bildirimler' : `Bildirimler, ${unread >= UNREAD_CAP ? `${UNREAD_CAP}+` : unread} yeni`

  return (
    <Link
      to={routes.notifications}
      aria-label={label}
      className="relative grid size-10 place-items-center rounded-full text-fg transition-colors duration-(--motion-fast) hover:bg-overlay-hover"
    >
      <Bell aria-hidden className="size-5" strokeWidth={1.75} />
      {unread > 0 && (
        <span aria-hidden className="absolute top-1 right-0.5 grid h-[18px] min-w-[18px] place-items-center rounded-full bg-cream px-1 text-[10.5px] leading-none font-semibold text-cream-fg tabular-nums">
          {unread >= UNREAD_CAP ? `${UNREAD_CAP}+` : unread}
        </span>
      )}
    </Link>
  )
}
