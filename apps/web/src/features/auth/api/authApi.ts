import { z } from 'zod'
import { apiRequest } from '@/shared/api/httpClient'

export const userSchema = z.object({
  id: z.string().uuid(),
  email: z.string(),
  displayName: z.string(),
  onboardingCompleted: z.boolean(),
  /** Shows the moderation link; the API checks the right itself on every call. */
  isModerator: z.boolean().optional(),
})

export const authResponseSchema = z.object({
  accessToken: z.string().min(1),
  accessTokenExpiresAtUtc: z.string(),
  user: userSchema,
})

export type User = z.infer<typeof userSchema>
export type AuthResponse = z.infer<typeof authResponseSchema>

export interface LoginInput {
  email: string
  password: string
}

export interface RegisterInput extends LoginInput {
  displayName: string
}

/* Auth endpoints never carry the access token; the refresh token rides in the httpOnly cookie. */

export const login = (input: LoginInput) =>
  apiRequest('/auth/login', authResponseSchema, { method: 'POST', body: input, anonymous: true })

export const register = (input: RegisterInput) =>
  apiRequest('/auth/register', authResponseSchema, { method: 'POST', body: input, anonymous: true })

export const refreshSession = () =>
  apiRequest('/auth/refresh', authResponseSchema, { method: 'POST', anonymous: true })

export const logout = () => apiRequest('/auth/logout', z.null(), { method: 'POST', anonymous: true })

export const fetchMe = (signal?: AbortSignal) => apiRequest('/auth/me', userSchema, { signal })

/** Always succeeds for a well-formed address: the API never reveals whether the account exists. */
export const forgotPassword = (email: string) =>
  apiRequest('/auth/forgot-password', z.null(), { method: 'POST', body: { email }, anonymous: true })

export const resetPassword = (input: { token: string; newPassword: string }) =>
  apiRequest('/auth/reset-password', z.null(), { method: 'POST', body: input, anonymous: true })
