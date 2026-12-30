import type { ReactNode } from 'react'
import { Link } from 'react-router'
import type { MediaSummary } from '@/entities/media/model'
import { useSession } from '@/features/auth/model/useSession'
import { useMediaInteractions } from '@/features/interactions/hooks/useMediaInteractions'
import { routes } from '@/shared/config/routes'
import { cn } from '@/shared/lib/cn'
import { buttonVariants } from '@/shared/ui/buttonVariants'

interface ListButtonProps {
  media: MediaSummary
  inWatchlist: boolean
  /** What putting it on the list is called here. */
  children: ReactNode
}

/** Puts the title on the list; once it is there, the next question is where to watch it. Key it by the title. */
export function ListButton({ media, inWatchlist, children }: ListButtonProps) {
  const signedIn = useSession().status === 'authenticated'
  const interactions = useMediaInteractions({
    mediaId: media.id,
    serverState: signedIn ? { isWatched: false, inWatchlist, reaction: 'None' } : null,
    source: 'Home',
  })
  const className = cn(buttonVariants({ variant: 'primary', size: 'lg' }), 'max-sm:min-w-0 max-sm:flex-1 sm:min-w-60')

  if (interactions.state?.inWatchlist) {
    return (
      <Link to={`${routes.media(media)}#detail-availability`} className={className}>
        Nerede izlenir?
      </Link>
    )
  }
  return (
    <button type="button" onClick={() => interactions.act('watchlist')} title={interactions.failed ? 'Kaydedilemedi, tekrar dene' : undefined} className={className}>
      {children}
    </button>
  )
}
