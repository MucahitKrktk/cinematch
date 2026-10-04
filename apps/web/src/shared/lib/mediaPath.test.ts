import { describe, expect, it } from 'vitest'
import { mediaIdFromSegment, mediaPath, slugify } from './mediaPath'

const id = '0191f0c2-7d1e-7c3a-9b6f-2a4d5e8f1b30'

describe('slugify (same vectors as the API)', () => {
  it.each([
    ['Interstellar', 'interstellar'],
    ['Yüzüklerin Efendisi: Yüzük Kardeşliği', 'yuzuklerin-efendisi-yuzuk-kardesligi'],
    ['ÇILGIN ŞEYLER ĞÖÜİ', 'cilgin-seyler-goui'],
    ['ışık ıslık', 'isik-islik'],
    ['İstanbul Kırmızısı', 'istanbul-kirmizisi'],
    ['Amélie', 'amelie'],
    ["Schindler's List", 'schindlers-list'],
    ['Schindler’s List', 'schindlers-list'],
    ['Fast & Furious 9', 'fast-furious-9'],
    ['  --Spider-Man:   No Way Home--  ', 'spider-man-no-way-home'],
    ['Straße Æon Øre Łódź', 'strasse-aeon-ore-lodz'],
    ['12 Angry Men', '12-angry-men'],
    ['Shōgun', 'shogun'],
  ])('%s → %s', (title, slug) => expect(slugify(title)).toBe(slug))

  it.each([null, undefined, '', '   ', '기생충', '!!! ???'])('%j has no slug', (title) => expect(slugify(title)).toBe(''))

  it('cuts long titles at a word boundary', () => {
    const slug = slugify('Dr. Strangelove or: How I Learned to Stop Worrying and Love the Bomb and Other Long Titles')
    expect(slug).toBe('dr-strangelove-or-how-i-learned-to-stop-worrying-and-love')
    expect(slugify('a'.repeat(200))).toHaveLength(60)
  })
})

describe('mediaPath', () => {
  it('uses /film for films and /dizi for series, with the id last', () => {
    expect(mediaPath({ id, type: 'Movie', title: 'Yüzüklerin Efendisi' })).toBe(`/film/yuzuklerin-efendisi-${id}`)
    expect(mediaPath({ id, type: 'TvShow', title: 'Riverdale' })).toBe(`/dizi/riverdale-${id}`)
  })

  it('is the id alone when the title has no Latin letters', () => {
    expect(mediaPath({ id, type: 'Movie', title: '기생충' })).toBe(`/film/${id}`)
  })
})

describe('mediaIdFromSegment', () => {
  it.each([
    [id, id],
    [`anything-${id}`, id],
    [`a-b-c-${id}`, id],
    [id.toUpperCase(), id],
  ])('%s → the id', (segment, expected) => expect(mediaIdFromSegment(segment)).toBe(expected))

  it.each(['not-an-id', 'abc', `x${id}`, id.slice(1), '', undefined])('%j is passed through for the API to answer', (segment) =>
    expect(mediaIdFromSegment(segment)).toBe(segment ?? ''),
  )
})
