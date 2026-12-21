import { ApiError } from './httpClient'

/** The API's (English) message for text its content filter refuses; the one place the client relies on it. */
const REFUSED = 'This text contains language that is not allowed.'

export const REFUSED_TEXT_COPY = 'Topluluk kurallarına uymayan bir ifade var. Düzeltip tekrar dene.'

/** The refused fields (`body`, `displayName`, `name`…) of a failed save; empty when it failed for another reason. */
export function refusedFields(error: unknown): string[] {
  if (!(error instanceof ApiError) || error.status !== 400) return []
  return Object.entries(error.problem?.errors ?? {})
    .filter(([, messages]) => messages.includes(REFUSED))
    .map(([field]) => field)
}
