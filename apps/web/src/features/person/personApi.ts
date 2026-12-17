import { z } from 'zod'
import { creditRoleSchema } from '@/features/media-detail/api/mediaDetailApi'
import { apiRequest } from '@/shared/api/httpClient'

const personSchema = z.object({
  id: z.string().uuid(),
  name: z.string(),
  profileUrl: z.string().url().nullable(),
  /** What the person does in the catalog's titles, most frequent first. */
  roles: z.array(creditRoleSchema),
  titleCount: z.number().int(),
  knownFor: z.string().nullable(),
  biography: z.string().nullable(),
  /** "tr", or the fallback language when no Turkish biography exists. */
  biographyLanguage: z.string().nullable(),
  birthday: z.string().nullable(),
  deathday: z.string().nullable(),
  placeOfBirth: z.string().nullable(),
  /** False when the biography source could not be reached. */
  profileComplete: z.boolean(),
})

export type Person = z.infer<typeof personSchema>

export const personKeys = { detail: (id: string) => ['person', id] as const }

export const fetchPerson = (id: string, signal?: AbortSignal) => apiRequest(`/people/${encodeURIComponent(id)}`, personSchema, { signal })
