import { StillCard } from '@/entities/media/ui/StillCard'
import { useInView } from '@/shared/lib/useInView'
import { ScrollRow } from '@/shared/ui/ScrollRow'
import { Skeleton } from '@/shared/ui/Skeleton'
import { useSimilar } from '../hooks/useMediaDetail'
import { DetailSection } from './DetailSection'

const columns =
  'auto-cols-[78%] sm:auto-cols-[calc((100%-0.875rem)/2)] md:auto-cols-[calc((100%-1.75rem)/3)] lg:auto-cols-[calc((100%-2.625rem)/4)] xl:auto-cols-[calc((100%-3.5rem)/5)]'

export function SimilarSection({ mediaId, signedIn }: { mediaId: string; signedIn: boolean }) {
  const [ref, inView] = useInView<HTMLElement>()
  const { data, isPending } = useSimilar(mediaId, inView)
  if (inView && !isPending && (!data || data.length === 0)) return null

  return (
    <DetailSection ref={ref} id="detail-similar" title={signedIn ? 'Sana benzer öneriler' : 'Benzer yapımlar'}>
      {!data ? (
        <div className={`grid grid-flow-col gap-3.5 overflow-hidden ${columns}`}>
          {Array.from({ length: 5 }, (_, i) => (
            <Skeleton key={i} className="aspect-[1.28] rounded-[22px]" />
          ))}
        </div>
      ) : (
        <ScrollRow label="Benzer yapımlar" className={columns}>
          {data.map((item) => (
            <StillCard key={item.media.id} media={item.media} matchPercent={signedIn ? item.matchPercent : undefined} />
          ))}
        </ScrollRow>
      )}
    </DetailSection>
  )
}
