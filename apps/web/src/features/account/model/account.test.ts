import { describe, expect, it } from 'vitest'
import { ApiError } from '@/shared/api/httpClient'
import { forgotPasswordSchema, resetPasswordSchema } from '@/features/auth/model/authSchemas'
import { readResetToken } from '@/features/auth/model/resetToken'
import { toAccountError } from './accountErrors'
import { changePasswordSchema, deleteAccountSchema, profileSchema } from './accountSchemas'
import { exportFileName } from './exportFile'

const problem = (status: number, errors?: Record<string, string[]>, retryAfter?: number) =>
  new ApiError(status, 'x', errors ? { errors } : undefined, retryAfter)

describe('readResetToken', () => {
  it.each([
    ['#token=abc-DEF_123', 'abc-DEF_123'],
    ['#a=1&token=xyz', 'xyz'],
    ['#token=a%2Bb', 'a+b'],
    ['', null],
    ['#', null],
    ['#token=', null],
    ['#other=1', null],
    ['#token=%E0%A4%A', null], // malformed escape never throws
  ])('%s → %s', (hash, expected) => expect(readResetToken(hash)).toBe(expected))

  it('ignores the query string: the secret lives in the fragment only', () => expect(readResetToken('?token=abc')).toBeNull())
})

describe('account schemas', () => {
  it('validates the display name like registration', () => {
    expect(profileSchema.safeParse({ displayName: '  Ay ' }).success).toBe(true)
    expect(profileSchema.safeParse({ displayName: 'A' }).success).toBe(false)
    expect(profileSchema.safeParse({ displayName: 'a'.repeat(51) }).success).toBe(false)
  })

  it('requires a strong, different and confirmed new password', () => {
    const ok = { currentPassword: 'Passw0rd!', newPassword: 'N3wPassword', confirm: 'N3wPassword' }
    expect(changePasswordSchema.safeParse(ok).success).toBe(true)
    expect(changePasswordSchema.safeParse({ ...ok, newPassword: 'short1', confirm: 'short1' }).success).toBe(false)
    expect(changePasswordSchema.safeParse({ ...ok, newPassword: 'nodigitshere', confirm: 'nodigitshere' }).success).toBe(false)
    expect(changePasswordSchema.safeParse({ ...ok, confirm: 'Different1' }).error?.issues[0]?.path).toEqual(['confirm'])
    const same = changePasswordSchema.safeParse({ currentPassword: 'Passw0rd!', newPassword: 'Passw0rd!', confirm: 'Passw0rd!' })
    expect(same.error?.issues[0]?.path).toEqual(['newPassword'])
    expect(changePasswordSchema.safeParse({ ...ok, currentPassword: '' }).success).toBe(false)
  })

  it('needs a password to delete, an e-mail to ask for a link and matching passwords to reset', () => {
    expect(deleteAccountSchema.safeParse({ password: '' }).success).toBe(false)
    expect(deleteAccountSchema.safeParse({ password: 'x' }).success).toBe(true)
    expect(forgotPasswordSchema.safeParse({ email: 'not-an-email' }).success).toBe(false)
    expect(forgotPasswordSchema.safeParse({ email: ' a@b.co ' }).success).toBe(true)
    expect(resetPasswordSchema.safeParse({ newPassword: 'N3wPassword', confirm: 'N3wPassword' }).success).toBe(true)
    expect(resetPasswordSchema.safeParse({ newPassword: 'N3wPassword', confirm: 'N3wPassword2' }).success).toBe(false)
  })
})

describe('toAccountError', () => {
  it('maps API field errors to Turkish field messages', () => {
    const view = toAccountError(problem(400, { currentPassword: ['The password is incorrect.'] }))
    expect(view.fields.currentPassword).toBe('Mevcut şifren hatalı.')
    expect(view.message).toBe('Bilgileri kontrol et.')
  })

  it('treats a dead reset link as its own message', () => {
    const view = toAccountError(problem(400, { token: ['This reset link is invalid or has expired.'] }))
    expect(view.fields.token).toBeDefined()
    expect(view.message).toBe(view.fields.token)
  })

  it('never shows server text, and ignores unknown fields', () => {
    const view = toAccountError(problem(400, { somethingElse: ['English server text'] }))
    expect(view.fields).toEqual({})
    expect(JSON.stringify(view)).not.toContain('English')
  })

  it('explains rate limits with the wait time and handles offline / unexpected failures', () => {
    expect(toAccountError(problem(429, undefined, 45)).message).toContain('45 saniye')
    expect(toAccountError(new TypeError('Failed to fetch')).message).toContain('Sunucuya ulaşılamadı')
    expect(toAccountError(problem(500)).message).toContain('Beklenmedik')
  })
})

describe('exportFileName', () => {
  it('uses the local date, zero padded', () => expect(exportFileName(new Date(2026, 0, 5))).toBe('cinematch-verilerim-20260105.json'))
})
