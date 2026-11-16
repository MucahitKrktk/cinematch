import { describe, expect, it } from 'vitest'
import { lifeLine, rolesLine, yearsBetween } from './personFormat'

describe('person formatting', () => {
  it('joins the catalog roles in Turkish', () => expect(rolesLine(['Cast', 'Director'])).toBe('Oyuncu · Yönetmen'))

  it('counts whole years, birthday not yet reached included', () => {
    expect(yearsBetween(new Date('1963-12-18T00:00:00Z'), new Date('2026-11-15T00:00:00Z'))).toBe(62)
    expect(yearsBetween(new Date('1963-12-18T00:00:00Z'), new Date('2026-12-18T00:00:00Z'))).toBe(63)
  })

  it('writes the life line for the living and the dead, and nothing without a birthday', () => {
    const now = new Date('2026-11-15T00:00:00Z')
    expect(lifeLine({ birthday: '1963-12-18', deathday: null }, now)).toBe('18 Aralık 1963 (62 yaşında)')
    expect(lifeLine({ birthday: '1946-02-21', deathday: '2016-01-14' }, now)).toBe('21 Şubat 1946 – 14 Ocak 2016 (69 yaşında öldü)')
    expect(lifeLine({ birthday: null, deathday: null }, now)).toBeNull()
    expect(lifeLine({ birthday: 'bozuk', deathday: null }, now)).toBeNull()
  })
})
