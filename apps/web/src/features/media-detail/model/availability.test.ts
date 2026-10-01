import { describe, expect, it } from 'vitest'
import type { Availability } from '../api/mediaDetailApi'
import { availabilityView, groupOffers } from './availability'

const offer = (service: string, type: string) => ({ service, type, url: null, logoUrl: null })
const answer = (status: Availability['status'], offers: Availability['offers'] = []): Availability => ({ status, countryCode: 'TR', offers, infoUrl: null })

describe('groupOffers', () => {
  it('groups by access type in display order, keeping the source order inside a group', () => {
    const groups = groupOffers([
      offer('Apple TV', 'Buy'), offer('Netflix', 'Subscription'), offer('YouTube', 'Ads'), offer('Apple TV', 'Rent'),
      offer('Disney Plus', 'Subscription'), offer('tabii', 'Free'),
    ])

    expect(groups.map((g) => g.type)).toEqual(['Subscription', 'Free', 'Ads', 'Rent', 'Buy'])
    expect(groups[0]?.offers.map((o) => o.service)).toEqual(['Netflix', 'Disney Plus'])
    expect(groups.map((g) => g.label)).toEqual(['Abonelikle izle', 'Ücretsiz', 'Reklamlı, ücretsiz', 'Kirala', 'Satın al'])
  })

  it('keeps an unknown type from a newer API instead of dropping it', () => {
    const groups = groupOffers([offer('X', 'Lease'), offer('Netflix', 'Subscription')])
    expect(groups.map((g) => g.type)).toEqual(['Subscription', 'Lease'])
    expect(groups[1]?.label).toBe('Lease')
  })

  it('has no groups without offers', () => expect(groupOffers([])).toEqual([]))
})

describe('availabilityView', () => {
  it('maps every API status, and a failed request, to one honest state', () => {
    expect(availabilityView(answer('Available', [offer('Netflix', 'Subscription')]), false)).toBe('offers')
    expect(availabilityView(answer('NoOffers'), false)).toBe('none')
    expect(availabilityView(answer('Unavailable'), false)).toBe('unavailable')
    expect(availabilityView(answer('NotConfigured'), false)).toBe('not-configured')
    expect(availabilityView(undefined, true)).toBe('unavailable') // a network error is "could not find out", not "nowhere"
    expect(availabilityView(answer('Available'), false)).toBe('none') // an "available" answer without offers is not shown as a list
  })
})
