import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useViewerKey } from '@/features/auth/model/useSession'
import { invalidateAfterInteraction } from '@/features/interactions/hooks/useMediaInteractions'
import { reviewKeys, setRating } from '@/features/reviews/api/reviewsApi'
import { mediaDetailKeys, type MediaDetail } from '../api/mediaDetailApi'

/**
 * The viewer's 1–10 rating of this title (null removes it). The server answers with the full interaction state — rating
 * implies watched, which also leaves the watchlist — and that state goes straight into the detail cache, so the hero
 * buttons and the stars agree at once.
 */
export function useRating(mediaId: string) {
  const viewer = useViewerKey()
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (rating: number | null) => setRating(mediaId, rating),
    onSuccess: (state) => {
      queryClient.setQueryData<MediaDetail>(mediaDetailKeys.detail(mediaId, viewer), (current) => (current ? { ...current, userState: state } : current))
      invalidateAfterInteraction(queryClient, mediaId)
      // The community average, and the rating shown next to the viewer's own review.
      void queryClient.invalidateQueries({ queryKey: reviewKeys.all })
    },
  })
}
