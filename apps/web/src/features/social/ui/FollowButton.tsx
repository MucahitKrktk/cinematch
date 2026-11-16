import { useQueryClient, type InfiniteData } from '@tanstack/react-query'
import { Check, UserPlus } from 'lucide-react'
import { useReducer, useRef } from 'react'
import { useViewerKey } from '@/features/auth/model/useSession'
import { cn } from '@/shared/lib/cn'
import { initialOptimistic, optimisticReducer, shownValue } from '@/shared/lib/optimistic'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { followUser, socialKeys, unfollowUser, type FollowingPage, type FollowState, type PublicProfile, type UserPage } from '../api/socialApi'
import { adjustFollowingCount, applyFollowToPages, applyFollowToProfile } from '../model/social'

interface FollowButtonProps {
  user: { id: string; displayName: string; isFollowing: boolean }
  /** `lead`: the one call to action on a profile; `row`: compact, in lists. */
  variant?: 'lead' | 'row'
}

/**
 * Follow / unfollow, optimistic: the new state shows at once, a second tap while the request is in flight is ignored,
 * a failure rolls back with a short message. The confirmed state is written into every loaded view of that member.
 */
export function FollowButton({ user, variant = 'row' }: FollowButtonProps) {
  const viewer = useViewerKey()
  const queryClient = useQueryClient()
  const [state, dispatch] = useReducer(optimisticReducer, initialOptimistic)
  const inFlight = useRef(false)
  const following = shownValue(state, user.id, user.isFollowing)

  const toggle = () => {
    if (inFlight.current) return
    inFlight.current = true
    const next = !following
    dispatch({ type: 'start', key: user.id, next })
    ;(next ? followUser(user.id) : unfollowUser(user.id))
      .then((result: FollowState) => {
        queryClient.setQueriesData<InfiniteData<UserPage>>({ queryKey: [...socialKeys.viewer(viewer), 'search'] }, (data) => data && applyFollowToPages(data, result))
        queryClient.setQueriesData<InfiniteData<UserPage>>({ queryKey: socialKeys.following(viewer) }, (data) => data && applyFollowToPages(data, result))
        queryClient.setQueryData<PublicProfile>(socialKeys.profile(viewer, user.id), (p) => p && applyFollowToProfile(p, result))
        dispatch({ type: 'settle', key: user.id })
        const delta = result.isFollowing === user.isFollowing ? 0 : result.isFollowing ? 1 : -1
        if (delta > 0) {
          void queryClient.invalidateQueries({ queryKey: socialKeys.following(viewer) }) // the new member joins the list
        } else {
          // Unfollowed: the row stays (re-follow with one tap); only the count changes now.
          queryClient.setQueriesData<InfiniteData<FollowingPage>>({ queryKey: socialKeys.following(viewer) }, (data) => data && adjustFollowingCount(data, delta))
          void queryClient.invalidateQueries({ queryKey: socialKeys.following(viewer), refetchType: 'none' })
        }
      })
      .catch(() => dispatch({ type: 'fail', key: user.id }))
      .finally(() => {
        inFlight.current = false
      })
  }

  const failed = state.failed === user.id
  return (
    <span className={cn('inline-flex flex-col items-end gap-1', variant === 'lead' && 'max-sm:w-full max-sm:items-stretch')}>
      <button
        type="button"
        onClick={toggle}
        aria-pressed={following}
        aria-busy={Boolean(state.pending[user.id]) || undefined}
        aria-label={following ? `${user.displayName} takibini bırak` : `${user.displayName} takip et`}
        className={cn(
          buttonVariants({ variant: following ? 'secondary' : variant === 'lead' ? 'primary' : 'secondary', size: variant === 'lead' ? 'md' : 'sm' }),
          variant === 'row' && !following && 'border-line-strong bg-surface text-fg hover:bg-surface-raised',
          following && 'border-line-strong bg-surface-raised text-fg-muted hover:text-fg',
        )}
      >
        {following ? <Check aria-hidden /> : <UserPlus aria-hidden />}
        {following ? 'Takip ediliyor' : 'Takip et'}
      </button>
      {failed && (
        <span role="alert" className="text-[12px] text-[#f08b8e] light:text-[#b42328]">
          Kaydedilemedi; geri alındı.
        </span>
      )}
    </span>
  )
}
