import { describe, expect, it } from 'vitest'
import { discoverTab, isActive, tabs } from './navigation'

const active = (path: string) => [...tabs, discoverTab].filter((t) => isActive(t, path)).map((t) => t.label)

describe('navigation', () => {
  it('marks exactly one place, also on the pages under it', () => {
    expect(active('/')).toEqual(['Ana Sayfa'])
    expect(active('/swipe')).toEqual(['Kaydır'])
    expect(active('/library/watched')).toEqual(['Filmlerim'])
    expect(active('/lists/42')).toEqual(['Filmlerim'])
    expect(active('/users/42')).toEqual(['Profil'])
    expect(active('/trends')).toEqual(['Keşfet'])
  })

  it('marks nothing on a page that belongs to no place', () => {
    expect(active('/film/dune-1')).toEqual([])
    expect(active('/privacy')).toEqual([])
  })
})
