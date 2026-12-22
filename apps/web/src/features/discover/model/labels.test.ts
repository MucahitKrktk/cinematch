import { describe, expect, it } from 'vitest'
import { runtimeLabel, yearLabel } from './labels'

describe('filter labels', () => {
  it('describe ranges', () => {
    expect(yearLabel({ yearFrom: 2010, yearTo: 2019 })).toBe('2010–2019')
    expect(yearLabel({ yearFrom: 2010 })).toBe('2010+')
    expect(yearLabel({ yearTo: 1989 })).toBe('1989 ve öncesi')
    expect(yearLabel({})).toBeNull()
    expect(runtimeLabel({ runtimeMax: 90 })).toBe('90 dk altı')
    expect(runtimeLabel({ runtimeMin: 150 })).toBe('150 dk üstü')
  })
})
