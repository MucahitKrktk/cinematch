import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useViewerKey } from '@/features/auth/model/useSession'
import {
  deleteReview,
  fetchCommunity,
  fetchMyReviews,
  fetchReviews,
  reportMember,
  reportReview,
  reviewKeys,
  saveReview,
  type ReportReason,
  type ReviewInput,
} from '../api/reviewsApi'

export function useCommunity(mediaId: string) {
  const viewer = useViewerKey()
  return useQuery({ queryKey: reviewKeys.community(mediaId, viewer), queryFn: ({ signal }) => fetchCommunity(mediaId, signal), staleTime: 30_000 })
}

export function useReviewList(mediaId: string) {
  const viewer = useViewerKey()
  return useInfiniteQuery({
    queryKey: reviewKeys.list(mediaId, viewer),
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => fetchReviews(mediaId, pageParam, signal),
    getNextPageParam: (last) => (last.hasMore ? last.page + 1 : undefined),
    staleTime: 30_000,
  })
}

export function useMyReviews() {
  const viewer = useViewerKey()
  return useInfiniteQuery({
    queryKey: reviewKeys.mine(viewer),
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => fetchMyReviews(pageParam, signal),
    getNextPageParam: (last) => (last.hasMore ? last.page + 1 : undefined),
    staleTime: 30_000,
  })
}

export type ReportTarget = { kind: 'review'; reviewId: string } | { kind: 'member'; userId: string } | { kind: 'list'; userId: string; listId: string }

export function useReport(target: ReportTarget) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ reason, note }: { reason: ReportReason; note: string }) =>
      target.kind === 'review' ? reportReview(target.reviewId, reason, note) : reportMember(target.userId, reason, note, target.kind === 'list' ? target.listId : undefined),
    // "Bildirdin" shows on the review afterwards.
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: reviewKeys.all }),
  })
}

/** Write / delete; every view of this title's reviews (and "Yorumlarım") refreshes afterwards. */
export function useReviewMutations(mediaId: string) {
  const queryClient = useQueryClient()
  const refresh = () => queryClient.invalidateQueries({ queryKey: reviewKeys.all })

  return {
    save: useMutation({ mutationFn: (input: ReviewInput) => saveReview(mediaId, input), onSuccess: refresh }),
    remove: useMutation({ mutationFn: () => deleteReview(mediaId), onSuccess: refresh }),
  }
}
