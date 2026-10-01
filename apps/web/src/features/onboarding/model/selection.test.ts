import { describe, expect, it } from 'vitest'
import { choosePreference, emptySelection, toggleWatched, toRequest } from './selection'

describe('onboarding selection', () => {
  it('toggles watched titles in pick order', () => {
    let s = toggleWatched(emptySelection, 'a')
    s = toggleWatched(s, 'b')
    s = toggleWatched(s, 'a')
    expect(toRequest(s)).toEqual([{ mediaId: 'b', preference: 'None' }])
  })

  it('sets and clears preferences without mutating the previous state', () => {
    const watched = toggleWatched(emptySelection, 'a')
    const liked = choosePreference(watched, 'a', 'Like')
    expect(watched.get('a')).toBe('None')
    expect(liked.get('a')).toBe('Like')
    expect(choosePreference(liked, 'a', 'Like').get('a')).toBe('None')
    expect(choosePreference(liked, 'a', 'Favorite').get('a')).toBe('Favorite')
  })

  it('ignores preferences for titles that are not selected', () => {
    expect(choosePreference(emptySelection, 'x', 'Like')).toBe(emptySelection)
  })
})
