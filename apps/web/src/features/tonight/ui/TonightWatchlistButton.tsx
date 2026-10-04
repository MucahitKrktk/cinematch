import { useQueryClient } from '@tanstack/react-query'
import { Check, Plus } from 'lucide-react'
import { useCallback } from 'react'
import { useSession } from '@/features/auth/model/useSession'
import type { InteractionState } from '@/features/interactions/api/interactionsApi'
import { useMediaInteractions } from '@/features/interactions/hooks/useMediaInteractions'
import { cn } from '@/shared/lib/cn'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { tonightQueryKeys, type TonightDecision, type TonightPick } from '../api/tonightApi'
import { markWatchlist } from '../model/decision'

/** Real watchlist state through the shared interaction API (source "Tonight"); guests are sent to login. */
export function TonightWatchlistButton({ pick, className }: { pick: TonightPick; className?: string }) {
  const session = useSession()
  const queryClient = useQueryClient()

  const onServerState = useCallback(
    (result: InteractionState) =>
      queryClient.setQueriesData<TonightDecision>({ queryKey: tonightQueryKeys.all }, (decision) =>
        decision ? markWatchlist(decision, result.mediaId, result.inWatchlist) : decision,
      ),
    [queryClient],
  )

  const interactions = useMediaInteractions({
    mediaId: pick.media.id,
    serverState:
      session.status === 'authenticated' ? { isWatched: false, inWatchlist: pick.inWatchlist, isFavorite: false, reaction: 'None' } : null,
    source: 'Tonight',
    onServerState,
  })
  const added = Boolean(interactions.state?.inWatchlist)

  return (
    <button
      type="button"
      aria-pressed={interactions.state ? added : undefined}
      aria-busy={interactions.pending.length > 0 || undefined}
      title={interactions.failed ? 'Kaydedilemedi, tekrar dene' : undefined}
      onClick={() => interactions.act('watchlist')}
      className={cn(buttonVariants({ variant: 'secondary' }), 'max-sm:px-4', added && 'border-cream/50 bg-cream/12', interactions.failed && 'border-dislike', className)}
    >
      {added ? <Check aria-hidden /> : <Plus aria-hidden />}
      <span className="sm:hidden">{added ? 'İzleme Listemde' : 'İzleme Listesi'}</span>
      <span className="max-sm:hidden">{added ? 'İzleme Listemde' : 'İzleme Listesine Ekle'}</span>
    </button>
  )
}
