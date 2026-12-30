import { describe, expect, it } from 'vitest'
import { parseFilters } from '@/features/catalog/model/filters'
import { catalogueParams, feelingHref, feelingOf, feelings } from './feelings'

const paramsOf = (href: string) => new URLSearchParams(href.split('?')[1])

describe('feelings', () => {
  it('every feeling opens the catalogue with exactly its own filters', () => {
    for (const f of feelings) {
      expect(parseFilters(paramsOf(feelingHref(f))), f.key).toEqual(f.filters)
      expect(feelingOf(paramsOf(feelingHref(f)))).toBe(f)
    }
  })

  it('keeps its name while other filters change and loses it with its genres', () => {
    const at = new URLSearchParams('genre=thriller&genre=action&feel=nefes-kesen')
    const withYear = catalogueParams(new URLSearchParams('genre=thriller&genre=action&yearFrom=2010'), at)
    expect(feelingOf(withYear)?.key).toBe('nefes-kesen')
    expect(catalogueParams(new URLSearchParams('genre=thriller'), at).has('feel')).toBe(false)
  })

  it('stays on the catalogue when the last filter is removed', () => {
    expect(catalogueParams(new URLSearchParams(), new URLSearchParams('genre=drama')).toString()).toBe('browse=all')
    expect(catalogueParams(new URLSearchParams('type=tv'), new URLSearchParams('browse=all')).toString()).toBe('type=tv')
  })
})
