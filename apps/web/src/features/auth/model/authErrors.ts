import { REFUSED_TEXT_COPY, refusedFields } from '@/shared/api/contentPolicy'
import { ApiError } from '@/shared/api/httpClient'

export type AuthField = 'email' | 'password' | 'displayName'

export interface AuthErrorView {
  message: string
  fields: Partial<Record<AuthField, string>>
}

const fieldMessages: Record<AuthField, string> = {
  email: 'Geçerli bir e-posta adresi gir.',
  password: 'Şifre en az 8 karakter olmalı; bir harf ve bir rakam içermeli.',
  displayName: 'Adın 2-50 karakter olmalı.',
}

/** Maps API failures to Turkish copy. Server messages are English and never shown verbatim. */
export function toAuthError(error: unknown, mode: 'login' | 'register'): AuthErrorView {
  if (!(error instanceof ApiError)) {
    return { message: 'Sunucuya ulaşılamadı. Bağlantını kontrol edip tekrar dene.', fields: {} }
  }

  switch (error.status) {
    case 400: {
      const fields = Object.fromEntries(
        Object.keys(error.problem?.errors ?? {})
          .filter((key): key is AuthField => key in fieldMessages)
          .map((key) => [key, refusedFields(error).includes(key) ? REFUSED_TEXT_COPY : fieldMessages[key]]),
      )
      return { message: 'Bilgileri kontrol et.', fields }
    }
    case 401:
      return { message: mode === 'login' ? 'E-posta veya şifre hatalı.' : 'Oturum açılamadı.', fields: {} }
    case 403:
      return { message: 'Hesabın topluluk kurallarına aykırı kullanım nedeniyle askıya alındı.', fields: {} }
    case 409:
      return { message: 'Bu e-posta ile kayıtlı bir hesap zaten var.', fields: { email: 'Bu e-posta kullanımda.' } }
    case 429:
      return { message: `Çok fazla deneme yaptın. ${waitText(error.retryAfterSeconds)} tekrar dene.`, fields: {} }
    default:
      return { message: 'Beklenmedik bir sorun oluştu. Tekrar dene.', fields: {} }
  }
}

/** The API's Retry-After as Turkish copy: "45 saniye sonra", "15 dakika sonra"; unknown → "Biraz sonra". */
export function waitText(seconds: number | undefined): string {
  if (seconds === undefined) return 'Biraz sonra'
  if (seconds < 60) return `${Math.max(1, seconds)} saniye sonra`
  return `${Math.ceil(seconds / 60)} dakika sonra`
}
