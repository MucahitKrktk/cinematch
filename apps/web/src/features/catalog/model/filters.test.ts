import { afterEach, describe, expect, it, vi } from 'vitest'
import { activeFilterCount, parseFilters, patchedSearchParams, sortKeyFromApi, toApiQuery, toSearchParams } from './filters'

const parse = (query: string) => parseFilters(new URLSearchParams(query))

describe('catalog URL state', () => {
  it('round-trips a combined filter set canonically', () => {
    const query = 'q=nolan&type=movie&genre=thriller&genre=crime&mood=dark&yearFrom=2015&yearTo=2020&rating=7.5&runtimeMax=120&lang=en&country=US&collection=top-rated&sort=rating'
    const filters = parse(query)
    expect(filters).toMatchObject({ q: 'nolan', type: 'movie', genres: ['thriller', 'crime'], mood: 'dark', yearFrom: 2015, rating: 7.5 })
    expect(toSearchParams(filters).toString()).toBe(query)
  })

  it('drops invalid values instead of failing', () => {
    const filters = parse('type=anime&genre=BAD!&mood=sleepy&yearFrom=abc&rating=42&lang=english&country=usa&person=123&collection=award-winners&sort=random')
    expect(filters).toEqual({ type: 'all', genres: [] })
  })

  it('repairs reversed ranges and removes duplicate genres', () => {
    const filters = parse('yearFrom=2020&yearTo=2000&runtimeMin=150&runtimeMax=90&genre=drama&genre=drama')
    expect(filters).toMatchObject({ yearFrom: 2000, yearTo: 2020, runtimeMin: 90, runtimeMax: 150, genres: ['drama'] })
  })

  it('never requests personal sorting for guests', () => {
    const filters = parse('sort=match&collection=for-you')
    expect(toApiQuery(filters, false)).toBe('pageSize=24')
    expect(toApiQuery(filters, true)).toBe('pageSize=24&collection=for-you&sort=Match')
  })

  it('maps UI values to API values and ignores relevance without a query', () => {
    expect(toApiQuery(parse('type=tv&sort=relevance'), true)).toBe('pageSize=24&type=TvShow')
    expect(toApiQuery(parse('q=dark&sort=relevance'), true)).toBe('pageSize=24&q=dark&sort=Relevance')
    expect(sortKeyFromApi('Match')).toBe('match')
    expect(sortKeyFromApi('Unknown')).toBeUndefined()
    expect(activeFilterCount(parse('genre=drama&genre=crime&rating=7&yearFrom=2000&type=movie'))).toBe(4)
  })
})

describe('quick successive filter changes', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('builds each change on the live URL, so an earlier change is never dropped', () => {
    // The page rendered with no filters; the router navigates after the first tap before the page re-renders.
    const location = { search: '' }
    vi.stubGlobal('location', location)

    location.search = '?' + patchedSearchParams({ type: 'movie' }).toString()
    location.search = '?' + patchedSearchParams({ genres: ['thriller'] }).toString()
    const last = patchedSearchParams({ rating: 7 })

    expect(parse(last.toString())).toMatchObject({ type: 'movie', genres: ['thriller'], rating: 7 })
  })

  it('still removes a filter when the patch clears it', () => {
    vi.stubGlobal('location', { search: '?type=tv&mood=dark' })
    expect(patchedSearchParams({ mood: undefined }).toString()).toBe('type=tv')
  })
})
