import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import type { MediaSummary } from '@/entities/media/model'
import { useViewerKey } from '@/features/auth/model/useSession'
import { routes } from '@/shared/config/routes'
import { Artwork } from '@/shared/ui/Artwork'
import { Button } from '@/shared/ui/Button'
import { Skeleton } from '@/shared/ui/Skeleton'
import { fetchSwipeBatch } from '../api/swipeApi'
import { BATCH_SIZE, summaryPicks, type LikedEntry } from '../model/deck'

interface Props {
  sessionId: string
  liked: readonly LikedEntry[]
  /** Everything judged in this session, so a decision still being saved is not suggested back. */
  decidedIds: readonly string[]
  onContinue: () => void
}

/** After the first ten decisions: what was learned, and what it already leads to. */
export function FirstSummary({ sessionId, liked, decidedIds, onContinue }: Props) {
  const viewer = useViewerKey()
  const picks = useQuery({
    queryKey: ['swipe-summary', viewer, sessionId],
    queryFn: ({ signal }) => fetchSwipeBatch(BATCH_SIZE, decidedIds, 'all', signal),
    select: (batch) => summaryPicks(batch.items),
    staleTime: Infinity,
  })
  const best = [...liked].sort((a, b) => b.matchPercent - a.matchPercent).slice(0, 2)

  return (
    <div data-testid="first-summary" className="flex w-full max-h-full max-w-[26rem] animate-rise-in flex-col rounded-[30px] bg-surface/80 p-5 shadow-[inset_0_0_0_1px_var(--glass-edge)] backdrop-blur-2xl sm:p-6">
      <div className="min-h-0 flex-1 overflow-y-auto">
      <h2 className="font-display text-[26px] leading-tight font-semibold text-fg">Seni tanımaya başladım.</h2>
      <p className="mt-2 text-[15px] leading-snug text-fg-muted">
        {best.length > 0 ? 'İlk kararlarından bunları öğrendim; her kaydırmada biraz daha netleşecek.' : 'Henüz sana göre olan çıkmadı; birkaç kart daha kaydır, sana uyanı bulalım.'}
      </p>
      {best.length > 0 && (
        <>
          <h3 className="mt-5 text-[13px] font-medium text-fg-muted">Sana göre olanlar</h3>
          <Posters items={best} />
        </>
      )}
      {picks.isPending ? (
        <Skeleton className="mt-5 h-44" />
      ) : (
        picks.data &&
        picks.data.length > 0 && (
          <>
            <h3 className="mt-5 text-[13px] font-medium text-fg-muted">Şimdi sana bunlar</h3>
            <Posters items={picks.data} percent />
          </>
        )
      )}
      </div>
      {/* Outside the scroll area: the way on is always in sight. */}
      <Button variant="primary" className="mt-4 w-full shrink-0" onClick={onContinue}>
        Kaydırmaya devam et
      </Button>
    </div>
  )
}

function Posters({ items, percent = false }: { items: readonly { media: MediaSummary; matchPercent: number }[]; percent?: boolean }) {
  return (
    <ul className="mt-2.5 grid grid-cols-3 gap-3">
      {items.map(({ media, matchPercent }) => (
        <li key={media.id}>
          <Link to={routes.media(media)} className="group block">
            <Artwork src={media.posterSmallUrl} alt="" className="aspect-[2/3] w-full rounded-[10px] object-cover" />
            <span className="mt-1.5 line-clamp-2 text-[13px] leading-snug font-medium text-fg group-hover:underline">{media.title}</span>
            {percent && <span className="text-[12.5px] text-fg-muted">%{matchPercent} uygun</span>}
          </Link>
        </li>
      ))}
    </ul>
  )
}
