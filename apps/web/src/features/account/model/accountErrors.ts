import { REFUSED_TEXT_COPY, refusedFields } from '@/shared/api/contentPolicy'
import { ApiError } from '@/shared/api/httpClient'
import { waitText } from '@/features/auth/model/authErrors'

export type AccountField = 'displayName' | 'currentPassword' | 'newPassword' | 'password' | 'token'

export interface AccountErrorView {
  message: string
  fields: Partial<Record<AccountField, string>>
}

const fieldMessages: Record<AccountField, string> = {
  displayName: 'Adın 2-50 karakter olmalı.',
  currentPassword: 'Mevcut şifren hatalı.',
  newPassword: 'Şifre en az 8 karakter olmalı; bir harf ve bir rakam içermeli; mevcut şifreden farklı olmalı.',
  password: 'Şifren hatalı.',
  token: 'Bu bağlantı geçersiz ya da süresi dolmuş.',
}

/** Maps account/reset API failures to Turkish copy. Server messages are English and never shown verbatim. */
export function toAccountError(error: unknown): AccountErrorView {
  if (!(error instanceof ApiError)) {
    return { message: 'Sunucuya ulaşılamadı. Bağlantını kontrol edip tekrar dene.', fields: {} }
  }
  switch (error.status) {
    case 400: {
      const fields = Object.fromEntries(
        Object.keys(error.problem?.errors ?? {})
          .filter((key): key is AccountField => key in fieldMessages)
          .map((key) => [key, refusedFields(error).includes(key) ? REFUSED_TEXT_COPY : fieldMessages[key]]),
      )
      return { message: fields.token ?? 'Bilgileri kontrol et.', fields }
    }
    case 429:
      return { message: `Çok fazla deneme yaptın. ${waitText(error.retryAfterSeconds)} tekrar dene.`, fields: {} }
    default:
      return { message: 'Beklenmedik bir sorun oluştu. Tekrar dene.', fields: {} }
  }
}
