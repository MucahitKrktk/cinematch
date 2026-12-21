import { REFUSED_TEXT_COPY, refusedFields } from '@/shared/api/contentPolicy'
import { ApiError } from '@/shared/api/httpClient'
import { waitText } from '@/features/auth/model/authErrors'
import { REVIEW_MAX_LENGTH } from '@/entities/review/model'
import type { ReportReason } from '../api/reviewsApi'

/** `null` when valid. The server applies the same rule (trimmed, 1–5000). */
export function validateReviewBody(body: string): string | null {
  const length = body.trim().length
  if (length === 0) return 'Yorumunu yaz.'
  if (length > REVIEW_MAX_LENGTH) return `Yorum en fazla ${REVIEW_MAX_LENGTH} karakter olabilir.`
  return null
}

/** Rating copy for the 1–10 control: the value being chosen, or the one already given. */
export function ratingLabel(value: number | null): string {
  if (value === null) return 'Henüz puanlamadın'
  return `${value}/10`
}

export const reportReasons: readonly { value: ReportReason; label: string }[] = [
  { value: 'Spam', label: 'Spam veya reklam' },
  { value: 'Abuse', label: 'Hakaret ya da taciz' },
  { value: 'Spoiler', label: 'İşaretlenmemiş spoiler' },
  { value: 'Other', label: 'Diğer' },
]

/** Share of the largest bucket per rating (10 → 1), for the distribution bars. */
export function distributionRows(distribution: readonly number[]): { rating: number; count: number; share: number }[] {
  const max = Math.max(1, ...distribution)
  return distribution.map((count, i) => ({ rating: i + 1, count, share: count / max })).reverse()
}

/** Turkish copy for review/rating/report failures; server text is never shown. */
export function toReviewError(error: unknown): string {
  if (!(error instanceof ApiError)) return 'Sunucuya ulaşılamadı. Bağlantını kontrol edip tekrar dene.'
  switch (error.status) {
    case 400:
      if (refusedFields(error).length > 0) return REFUSED_TEXT_COPY
      return `Yorum 1-${REVIEW_MAX_LENGTH} karakter olmalı.`
    case 404:
      return 'Bu içerik artık yok.'
    case 409:
      return 'Başka bir sekmede değişti. Sayfayı yenileyip tekrar dene.'
    case 422:
      return 'Bu işlem yapılamıyor.'
    case 429:
      return `Çok fazla işlem yaptın. ${waitText(error.retryAfterSeconds)} tekrar dene.`
    default:
      return 'Beklenmedik bir sorun oluştu. Tekrar dene.'
  }
}
