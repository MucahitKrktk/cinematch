import { describe, expect, it } from 'vitest'
import type { PublicProfile, UserPage } from '../api/socialApi'
import { adjustFollowingCount, applyFollowToPages, applyFollowToProfile, eraLabel, followerLabel, typeLean } from './social'

const card = (id: string, isFollowing = false, followerCount = 3) => ({ id, displayName: id, followerCount, isFollowing })
const page = (ids: string[]): UserPage => ({ items: ids.map((id) => card(id)), page: 1, pageSize: 20, totalCount: ids.length, hasMore: false })

describe('follow cache updates', () => {
  it('writes the confirmed state into every loaded page showing the member', () => {
    const next = applyFollowToPages({ pages: [page(['a', 'b']), page(['b', 'c'])], pageParams: [1, 2] }, { userId: 'b', isFollowing: true, followerCount: 4 })
    expect(next.pages.flatMap((p) => p.items.map((u) => [u.id, u.isFollowing, u.followerCount]))).toEqual([
      ['a', false, 3], ['b', true, 4], ['b', true, 4], ['c', false, 3],
    ])
  })

  it('moves the own following count and never below zero', () => {
    const data = { pages: [{ ...page(['a']), followerCount: 2, followingCount: 1 }], pageParams: [1] }
    expect(adjustFollowingCount(data, -1).pages[0]?.followingCount).toBe(0)
    expect(adjustFollowingCount(adjustFollowingCount(data, -1), -1).pages[0]?.followingCount).toBe(0)
    expect(adjustFollowingCount(data, 0)).toBe(data)
  })

  it('updates only the matching profile', () => {
    const profile: PublicProfile = { id: 'a', displayName: 'A', followerCount: 1, followingCount: 0, isFollowing: true, isSelf: false, isBlocked: false, taste: null }
    expect(applyFollowToProfile(profile, { userId: 'a', isFollowing: false, followerCount: 0 })).toMatchObject({ isFollowing: false, followerCount: 0 })
    expect(applyFollowToProfile(profile, { userId: 'b', isFollowing: false, followerCount: 0 })).toBe(profile)
  })
})

describe('public taste copy', () => {
  it('describes the movie/series lean only when one side clearly leads', () => {
    expect(typeLean({ movie: 0.8, tvShow: 0.2 })).toBe('Çoğunlukla film izliyor')
    expect(typeLean({ movie: 0.3, tvShow: 0.7 })).toBe('Çoğunlukla dizi izliyor')
    expect(typeLean({ movie: 0.55, tvShow: 0.45 })).toBe('Film ve diziyi dengeli izliyor')
    expect(typeLean(null)).toBeNull()
    expect(typeLean({ movie: 0, tvShow: 0 })).toBeNull() // no lean either way: say nothing
  })

  it('labels eras and counts', () => {
    expect(eraLabel('2010-2019')).toBe('2010–2019')
    expect(eraLabel(null)).toBeNull()
    expect(followerLabel(1250)).toBe('1.250 takipçi')
  })
})
