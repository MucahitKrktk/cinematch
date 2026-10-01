import type { InfiniteData } from '@tanstack/react-query'
import { eraLabels } from '@/features/profile/model/taste'
import type { FollowingPage, FollowState, PublicProfile, PublicTaste, UserPage } from '../api/socialApi'

const number = new Intl.NumberFormat('tr-TR')

export const followerLabel = (n: number) => `${number.format(n)} takipçi`

/** A confirmed follow/unfollow written into every loaded page that shows this member. */
export function applyFollowToPages<T extends UserPage>(data: InfiniteData<T>, state: FollowState): InfiniteData<T> {
  return {
    ...data,
    pages: data.pages.map((page) => ({
      ...page,
      items: page.items.map((u) => (u.id === state.userId ? { ...u, isFollowing: state.isFollowing, followerCount: state.followerCount } : u)),
    })),
  }
}

/** The viewer's own "following" count after a confirmed change (the list itself refetches when someone is added). */
export function adjustFollowingCount(data: InfiniteData<FollowingPage>, delta: number): InfiniteData<FollowingPage> {
  return delta === 0 ? data : { ...data, pages: data.pages.map((page) => ({ ...page, followingCount: Math.max(0, page.followingCount + delta) })) }
}

export function applyFollowToProfile(profile: PublicProfile, state: FollowState): PublicProfile {
  return profile.id === state.userId ? { ...profile, isFollowing: state.isFollowing, followerCount: state.followerCount } : profile
}

/** Third person, quiet: what a member's shared taste says, never numbers pretending precision. */
export const publicStageCopy: Record<PublicTaste['stage'], { lead: string; emphasis: string }> = {
  Starting: { lead: 'Zevki', emphasis: 'yeni oluşuyor' },
  Forming: { lead: 'Zevki', emphasis: 'şekilleniyor' },
  Strong: { lead: 'Belirgin bir', emphasis: 'zevki var' },
}

/** "Çoğunlukla film izliyor" / "Film ve dizi dengeli" — only when one side clearly leads. */
export function typeLean(types: PublicTaste['types']): string | null {
  if (!types || types.movie + types.tvShow <= 0) return null
  if (types.movie >= 0.65) return 'Çoğunlukla film izliyor'
  if (types.tvShow >= 0.65) return 'Çoğunlukla dizi izliyor'
  return 'Film ve diziyi dengeli izliyor'
}

export const eraLabel = (key: string | null) => (key ? (eraLabels[key] ?? null) : null)

export const genreHref = (slug: string) => `/discover?genre=${encodeURIComponent(slug)}`
