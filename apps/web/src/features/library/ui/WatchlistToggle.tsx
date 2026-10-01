import { useQueryClient } from '@tanstack/react-query'
import { Check, Plus } from 'lucide-react'
import { useCallback } from 'react'
import { useSession, useViewerKey } from '@/features/auth/model/useSession'
import { homeQueryKeys, type HomeFeed } from '@/features/home/api/homeFeed'
import type { InteractionSource, InteractionState } from '@/features/interactions/api/interactionsApi'
import { useMediaInteractions } from '@/features/interactions/hooks/useMediaInteractions'
import { cn } from '@/shared/lib/cn'

interface WatchlistToggleProps {
  mediaId: string
  title: string
  inWatchlist: boolean
  className?: string
  /** Where the action happened (interaction events); Home by default. */
  source?: InteractionSource
  /** Lets the owning screen write the confirmed state into its own cache (the Home feed is always patched). */
  onChange?: (inWatchlist: boolean) => void
}

/** "+" on artwork cards (Home, Trends): real watchlist state, persisted through the shared interaction API. */
export function WatchlistToggle({ mediaId, title, inWatchlist, className, source = 'Home', onChange }: WatchlistToggleProps) {
  const session = useSession()
  const viewer = useViewerKey()
  const queryClient = useQueryClient()

  const onServerState = useCallback(
    (result: InteractionState) => {
      onChange?.(result.inWatchlist)
      queryClient.setQueryData<HomeFeed>(homeQueryKeys.feed(viewer), (feed) =>
        feed
          ? {
              ...feed,
              inWatchlist: result.inWatchlist
                ? [...new Set([...feed.inWatchlist, mediaId])]
                : feed.inWatchlist.filter((id) => id !== mediaId),
            }
          : feed,
      )
    },
    [queryClient, viewer, mediaId, onChange],
  )

  const interactions = useMediaInteractions({
    mediaId,
    // Home only knows the watchlist bit; the other fields are irrelevant to this control.
    serverState: session.status === 'authenticated' ? { isWatched: false, inWatchlist, isFavorite: false, reaction: 'None' } : null,
    source,
    onServerState,
  })
  const added = Boolean(interactions.state?.inWatchlist)
  const Icon = added ? Check : Plus

  return (
    <button
      type="button"
      aria-pressed={interactions.state ? added : undefined}
      aria-label={added ? `${title} izleme listesinden çıkar` : `${title} izleme listesine ekle`}
      title={interactions.failed ? 'Kaydedilemedi, tekrar dene' : undefined}
      onClick={() => interactions.act('watchlist')}
      className={cn(
        'grid size-8 place-items-center rounded-full border backdrop-blur-md',
        'transition-[background-color,border-color,transform] duration-(--motion-fast) ease-standard active:scale-90',
        added
          ? 'border-cream bg-cream text-cream-fg'
          : 'border-white/55 bg-media-scrim/35 text-media-fg hover:border-white hover:bg-media-scrim/60',
        interactions.failed && 'border-dislike',
        className,
      )}
    >
      <Icon aria-hidden className="size-4" strokeWidth={2} />
    </button>
  )
}
