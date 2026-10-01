import { z } from 'zod'
import { apiRequest } from '@/shared/api/httpClient'
import { userSchema } from '@/features/auth/api/authApi'

export const updateProfile = (displayName: string) =>
  apiRequest('/users/me', userSchema, { method: 'PATCH', body: { displayName } })

/** The API keeps this session and ends every other one. */
export const changePassword = (input: { currentPassword: string; newPassword: string }) =>
  apiRequest('/auth/password', z.null(), { method: 'PUT', body: input })

/** Permanent. The password is re-checked by the API. */
export const deleteAccount = (password: string) =>
  apiRequest('/users/me', z.null(), { method: 'DELETE', body: { password } })

/** The member's own data as JSON, saved to a file by the caller. */
export const exportAccountData = () => apiRequest('/users/me/export', z.unknown())
