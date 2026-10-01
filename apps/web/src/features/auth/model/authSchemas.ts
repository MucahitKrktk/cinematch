import { z } from 'zod'

/* Mirrors the API's FluentValidation rules so most mistakes are caught before a round trip. */

export const email = z.string().trim().min(1, 'E-posta adresini gir.').email('Geçerli bir e-posta adresi gir.').max(254)

export const loginSchema = z.object({
  email,
  password: z.string().min(1, 'Şifreni gir.'),
})

export const displayName = z.string().trim().min(2, 'Adın en az 2 karakter olmalı.').max(50, 'Adın en fazla 50 karakter olabilir.')

/** The same rule set for registration, password change and reset. */
export const newPassword = z
  .string()
  .min(8, 'En az 8 karakter olmalı.')
  .max(128, 'En fazla 128 karakter olabilir.')
  .regex(/[A-Za-z]/, 'En az bir harf içermeli.')
  .regex(/[0-9]/, 'En az bir rakam içermeli.')

export const registerSchema = z.object({ displayName, email, password: newPassword })

export const forgotPasswordSchema = z.object({ email })

export const resetPasswordSchema = z
  .object({ newPassword, confirm: z.string().min(1, 'Şifreni tekrar gir.') })
  .refine((v) => v.newPassword === v.confirm, { path: ['confirm'], message: 'Şifreler eşleşmiyor.' })

export type LoginValues = z.infer<typeof loginSchema>
export type RegisterValues = z.infer<typeof registerSchema>
export type ForgotPasswordValues = z.infer<typeof forgotPasswordSchema>
export type ResetPasswordValues = z.infer<typeof resetPasswordSchema>
