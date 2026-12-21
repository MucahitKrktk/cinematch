import { describe, expect, it } from 'vitest'
import { refusedFields } from './contentPolicy'
import { ApiError } from './httpClient'

describe('refusedFields', () => {
  it('names the fields the content filter refused, and only those', () => {
    const error = new ApiError(400, 'x', { errors: { name: ['This text contains language that is not allowed.'], description: ['Too long.'] } })
    expect(refusedFields(error)).toEqual(['name'])
  })

  it('is empty for any other failure', () => {
    expect(refusedFields(new ApiError(500, 'x'))).toEqual([])
    expect(refusedFields(new Error('offline'))).toEqual([])
  })
})
