import { z } from 'zod'
import { displayName, newPassword } from '@/features/auth/model/authSchemas'

export const profileSchema = z.object({ displayName })

export const changePasswordSchema = z
  .object({
    currentPassword: z.string().min(1, 'Mevcut şifreni gir.'),
    newPassword,
    confirm: z.string().min(1, 'Yeni şifreni tekrar gir.'),
  })
  .refine((v) => v.newPassword === v.confirm, { path: ['confirm'], message: 'Şifreler eşleşmiyor.' })
  .refine((v) => v.newPassword !== v.currentPassword, { path: ['newPassword'], message: 'Yeni şifre mevcut şifreden farklı olmalı.' })

export const deleteAccountSchema = z.object({ password: z.string().min(1, 'Şifreni gir.') })

export type ProfileValues = z.infer<typeof profileSchema>
export type ChangePasswordValues = z.infer<typeof changePasswordSchema>
export type DeleteAccountValues = z.infer<typeof deleteAccountSchema>
