import { useEffect, type CSSProperties } from 'react'
import { useLocation, useNavigate, useParams } from 'react-router'
import { ApiError } from '@/shared/api/httpClient'
import { routes } from '@/shared/config/routes'
import { mediaIdFromSegment } from '@/shared/lib/mediaPath'
import { useAmbientColor } from '@/shared/lib/useAmbientColor'
import { useDocumentMeta } from '@/shared/lib/useDocumentMeta'
import { usePrefersReducedMotion } from '@/shared/motion/usePrefersReducedMotion'
import type { MediaDetail } from './api/mediaDetailApi'
import { useDetailInteractions } from './hooks/useDetailInteractions'
import { useMediaDetail } from './hooks/useMediaDetail'
import { shareDescription, typeLabel } from './model/format'
import { AudienceSection } from './ui/AudienceSection'
import { AvailabilitySection } from './ui/AvailabilitySection'
import { CastSection } from './ui/CastSection'
import { DetailHero } from './ui/DetailHero'
import { DetailError, DetailNotFound, DetailSkeleton } from './ui/DetailStates'
import { FactsSection } from './ui/FactsSection'
import { MatchSection } from './ui/MatchSection'
import { OverviewSection } from './ui/OverviewSection'
import { SimilarSection } from './ui/SimilarSection'

export function MediaDetailPage() {
  // /film/{slug}-{id} and /dizi/{slug}-{id} (the slug is cosmetic), or the old /movie/{id}.
  const { slugAndId, mediaId } = useParams()
  const query = useMediaDetail(mediaIdFromSegment(slugAndId ?? mediaId))

  if (query.isPending) return <DetailSkeleton />
  if (query.isError) {
    return query.error instanceof ApiError && query.error.status === 404 ? (
      <DetailNotFound />
    ) : (
      <DetailError onRetry={() => void query.refetch()} />
    )
  }
  return <DetailView detail={query.data} />
}

function DetailView({ detail }: { detail: MediaDetail }) {
  const interactions = useDetailInteractions(detail)
  const ambient = useAmbientColor(detail.backdropSmallUrl)
  const { pathname, search, hash } = useLocation()
  const navigate = useNavigate()
  const reduceMotion = usePrefersReducedMotion()

  // An old /movie/{id} link, or one whose slug or type is off, becomes the canonical address in place (the server redirects the
  // same URLs on a fresh request), so what is in the address bar is what gets bookmarked and shared.
  const canonicalPath = routes.media(detail)
  useEffect(() => {
    if (pathname !== canonicalPath) navigate(`${canonicalPath}${search}${hash}`, { replace: true })
  }, [pathname, canonicalPath, search, hash, navigate])

  // Deep links such as "Bunu İzle" → "#detail-availability" land on their section once the page has rendered.
  useEffect(() => {
    if (!hash) return
    document.getElementById(decodeURIComponent(hash.slice(1)))?.scrollIntoView({ behavior: reduceMotion ? 'auto' : 'smooth', block: 'start' })
  }, [hash, detail.id, reduceMotion])

  useDocumentMeta({
    title: detail.year ? `${detail.title} (${detail.year})` : detail.title,
    description: shareDescription(detail.overview, `${detail.title} — ${typeLabel(detail.type)} · CineMatch`),
    image: detail.backdropSmallUrl ?? detail.posterUrl,
    type: detail.type === 'TvShow' ? 'video.tv_show' : 'video.movie',
  })

  return (
    <article
      className="ambient-transition relative isolate"
      style={ambient ? ({ '--ambient': ambient } as CSSProperties) : undefined}
    >
      <DetailHero detail={detail} interactions={interactions} />

      <div className="space-y-16 px-(--gutter) pt-4 pb-20">
        <OverviewSection detail={detail} />
        <MatchSection detail={detail} />
        <CastSection detail={detail} />
        <div className="grid gap-16 lg:grid-cols-2 lg:gap-12">
          <FactsSection detail={detail} />
          <AvailabilitySection mediaId={detail.id} />
        </div>
        <AudienceSection detail={detail} />
        <SimilarSection mediaId={detail.id} signedIn={detail.userState !== null} />
      </div>
    </article>
  )
}
