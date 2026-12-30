import { describe, expect, it } from 'vitest'
import { formatCount } from './count'

describe('formatCount', () => {
  it('groups thousands, never caps and never goes below zero', () => {
    expect([0, 21, 1234, 1_000_000, -3].map(formatCount)).toEqual(['0', '21', '1.234', '1.000.000', '0'])
  })
})
