import type { Availability } from '../api/mediaDetailApi'

type Offer = Availability['offers'][number]

/** How a title can be watched, in the order shown: ways that cost nothing per title first. */
const groupOrder = ['Subscription', 'Free', 'Ads', 'Rent', 'Buy'] as const

export const offerTypeLabel: Record<string, string> = {
  Subscription: 'Abonelikle izle',
  Free: 'Ücretsiz',
  Ads: 'Reklamlı, ücretsiz',
  Rent: 'Kirala',
  Buy: 'Satın al',
}

export interface OfferGroup {
  type: string
  label: string
  offers: Offer[]
}

/** Offers grouped by access type in display order; an unknown type from a newer API is kept (last) rather than dropped. */
export function groupOffers(offers: readonly Offer[]): OfferGroup[] {
  const types = [...new Set(offers.map((o) => o.type))]
  const rank = (type: string) => {
    const index = (groupOrder as readonly string[]).indexOf(type)
    return index === -1 ? groupOrder.length : index
  }
  return types
    .sort((a, b) => rank(a) - rank(b))
    .map((type) => ({ type, label: offerTypeLabel[type] ?? type, offers: offers.filter((o) => o.type === type) }))
}

export type AvailabilityView = 'offers' | 'none' | 'unavailable' | 'not-configured'

/** One state per response: a failed request or an `Unavailable` answer both mean "could not find out", never "nowhere". */
export function availabilityView(data: Availability | undefined, failed: boolean): AvailabilityView {
  if (failed) return 'unavailable'
  switch (data?.status) {
    case 'Available':
      return data.offers.length > 0 ? 'offers' : 'none'
    case 'NoOffers':
      return 'none'
    case 'Unavailable':
      return 'unavailable'
    default:
      return 'not-configured'
  }
}

export const availabilityMessages: Record<Exclude<AvailabilityView, 'offers'>, string> = {
  none: 'Türkiye’de şu an bu yapımı sunan bir platform bulunamadı.',
  unavailable: 'Platform bilgisi şu an alınamadı. Daha sonra tekrar bak.',
  'not-configured': 'İzleme platformu bilgisi şu an sunulmuyor. Şimdilik izleme listene ekleyip kolayca geri dönebilirsin.',
}
