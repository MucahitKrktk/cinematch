import { describe, expect, it } from 'vitest'
import { ApiError } from '@/shared/api/httpClient'
import { distributionRows, ratingLabel, reportReasons, toReviewError, validateReviewBody } from './reviewForm'

describe('validateReviewBody', () => {
  it('requires text and counts the trimmed length, like the server', () => {
    expect(validateReviewBody('')).not.toBeNull()
    expect(validateReviewBody('   \n  ')).not.toBeNull()
    expect(validateReviewBody('  iyi  ')).toBeNull()
    expect(validateReviewBody('a'.repeat(5000))).toBeNull()
    expect(validateReviewBody('a'.repeat(5001))).toContain('5000')
    expect(validateReviewBody(`  ${'a'.repeat(5000)}  `)).toBeNull()
  })
})

describe('ratingLabel', () => {
  it('says what the viewer gave', () => {
    expect(ratingLabel(null)).toBe('Henüz puanlamadın')
    expect(ratingLabel(8)).toBe('8/10')
  })
})

describe('distributionRows', () => {
  it('lists 10 down to 1 with bars relative to the busiest rating', () => {
    const rows = distributionRows([0, 0, 0, 0, 2, 0, 0, 0, 0, 4])
    expect(rows.map((r) => r.rating)).toEqual([10, 9, 8, 7, 6, 5, 4, 3, 2, 1])
    expect(rows[0]).toEqual({ rating: 10, count: 4, share: 1 })
    expect(rows.find((r) => r.rating === 5)?.share).toBe(0.5)
  })

  it('does not divide by zero without ratings', () => expect(distributionRows(new Array<number>(10).fill(0)).every((r) => r.share === 0)).toBe(true))
})

describe('toReviewError', () => {
  it('maps failures to Turkish copy and never shows server text', () => {
    expect(toReviewError(new ApiError(400, 'English'))).toContain('5000')
    expect(toReviewError(new ApiError(404, 'x'))).toContain('artık yok')
    expect(toReviewError(new ApiError(429, 'x', undefined, 30))).toContain('30 saniye')
    expect(toReviewError(new ApiError(500, 'English'))).toContain('Beklenmedik')
    expect(toReviewError(new TypeError('Failed to fetch'))).toContain('Sunucuya ulaşılamadı')
    expect(toReviewError(new ApiError(400, 'English'))).not.toContain('English')
  })
})

describe('reportReasons', () => {
  it('offers exactly the reasons the API accepts', () => expect(reportReasons.map((r) => r.value)).toEqual(['Spam', 'Abuse', 'Spoiler', 'Other']))
})
