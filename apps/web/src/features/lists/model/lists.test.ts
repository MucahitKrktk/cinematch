import { describe, expect, it } from 'vitest'
import type { ListDetail, ListPage, ListSummary } from '../api/listsApi'
import { applyChangeToPage, initialOptimistic, listMeta, optimisticReducer, removeFromDetail, shownValue, toListInput, validateListInput } from './lists'

const summary = (id: string, overrides: Partial<ListSummary> = {}): ListSummary => ({
  id, name: id, description: null, itemCount: 2, previewPosters: [], createdAtUtc: '2026-09-24T10:00:00Z', updatedAtUtc: '2026-09-24T10:00:00Z', containsMedia: false, isPublic: false, ...overrides,
})
const change = (listId: string, inList: boolean, itemCount: number) => ({ listId, mediaId: 'm1', inList, itemCount, updatedAtUtc: '2026-09-24T11:00:00Z' })

describe('optimistic toggles', () => {
  it('shows the new value at once and settles to the server value', () => {
    let state = optimisticReducer(initialOptimistic, { type: 'start', key: 'a', next: true })
    expect(shownValue(state, 'a', false)).toBe(true)
    state = optimisticReducer(state, { type: 'settle', key: 'a' })
    expect(shownValue(state, 'a', true)).toBe(true) // the cache now carries the server's answer
    expect(state.pending).toEqual({})
  })

  it('ignores a second tap while the first request is in flight (double click)', () => {
    const first = optimisticReducer(initialOptimistic, { type: 'start', key: 'a', next: true })
    const second = optimisticReducer(first, { type: 'start', key: 'a', next: false })
    expect(second).toBe(first)
    expect(shownValue(second, 'a', false)).toBe(true)
  })

  it('rolls back to the server value on failure and reports which one failed', () => {
    let state = optimisticReducer(initialOptimistic, { type: 'start', key: 'a', next: true })
    state = optimisticReducer(state, { type: 'start', key: 'b', next: false })
    state = optimisticReducer(state, { type: 'fail', key: 'a' })
    expect(shownValue(state, 'a', false)).toBe(false)
    expect(shownValue(state, 'b', true)).toBe(false) // other rows keep their own pending change
    expect(state.failed).toBe('a')
    expect(optimisticReducer(state, { type: 'dismiss' }).failed).toBeNull()
  })
})

describe('cache updates', () => {
  it('writes a confirmed add into the picker page', () => {
    const page: ListPage = { items: [summary('a'), summary('b')], page: 1, pageSize: 100, totalCount: 2, hasMore: false }
    const next = applyChangeToPage(page, change('b', true, 3))
    expect(next.items.map((l) => [l.id, l.containsMedia, l.itemCount])).toEqual([['a', false, 2], ['b', true, 3]])
  })

  it('removes a title from every loaded page of a list', () => {
    const media = (id: string) => ({ media: { id, type: 'Movie' as const, title: id, year: 2020, runtimeMinutes: 100, posterUrl: null, posterSmallUrl: null, backdropUrl: null, backdropSmallUrl: null, tagline: null, genres: [], rating: null }, matchPercent: 80, addedAtUtc: '2026-09-24T10:00:00Z' })
    const page = (items: string[]): ListDetail => ({ list: summary('a'), items: items.map(media), page: 1, pageSize: 48, totalCount: 3, hasMore: false })
    const next = removeFromDetail({ pages: [page(['m0', 'm1']), page(['m2'])], pageParams: [1, 2] }, change('a', false, 2))
    expect(next.pages.flatMap((p) => p.items.map((i) => i.media.id))).toEqual(['m0', 'm2'])
    expect(next.pages.map((p) => p.list.itemCount)).toEqual([2, 2])
  })
})

describe('list form', () => {
  it('requires a name and bounds lengths', () => {
    expect(validateListInput('  ', '')).toEqual({ name: 'Listene bir ad ver.' })
    expect(validateListInput('a'.repeat(81), 'b'.repeat(301))).toMatchObject({ name: expect.stringContaining('80'), description: expect.stringContaining('300') })
    expect(validateListInput('Nolan', '')).toEqual({})
  })

  it('sends trimmed values and no blank description', () => {
    expect(toListInput('  Nolan ', '   ')).toEqual({ name: 'Nolan', description: null })
  })

  it('describes size and freshness', () => {
    const now = Date.parse('2026-09-24T13:00:00Z')
    expect(listMeta(12, '2026-09-24T10:00:00Z', now)).toBe('12 yapım · 3 saat önce güncellendi')
    expect(listMeta(0, '2026-09-24T12:59:50Z', now)).toBe('Henüz yapım yok · az önce güncellendi')
  })
})
