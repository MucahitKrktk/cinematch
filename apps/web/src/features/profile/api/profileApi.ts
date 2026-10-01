import { z } from 'zod'
import { mediaSummarySchema } from '@/entities/media/model'
import { libraryCountsSchema } from '@/features/library/api/libraryApi'
import { apiRequest } from '@/shared/api/httpClient'

const genreShareSchema = z.object({ slug: z.string(), name: z.string(), share: z.number(), affinity: z.number() })
const bucketSchema = z.object({ key: z.string(), from: z.number().int().nullable(), to: z.number().int().nullable(), share: z.number() })

const tasteSchema = z.object({
  stage: z.enum(['Starting', 'Forming', 'Strong']),
  signalCount: z.number().int(),
  positiveCount: z.number().int(),
  topGenres: z.array(genreShareSchema),
  lessPreferred: z.array(genreShareSchema),
  eras: z.array(bucketSchema).nullable(),
  runtimes: z.array(bucketSchema).nullable(),
  types: z.object({ movie: z.number(), tvShow: z.number() }).nullable(),
  ratings: z.object({ ratedCount: z.number().int(), averageRating: z.number(), averageCommunityRating: z.number().nullable() }).nullable(),
  representative: z.array(mediaSummarySchema),
})

const profileSchema = z.object({
  id: z.string().uuid(),
  displayName: z.string(),
  memberSinceUtc: z.string(),
  counts: libraryCountsSchema,
  taste: tasteSchema,
})

export type Profile = z.infer<typeof profileSchema>
export type Taste = Profile['taste']
export type Bucket = z.infer<typeof bucketSchema>

export const profileKeys = { me: (viewer: string) => ['profile', viewer] as const }

export const fetchProfile = (signal?: AbortSignal) => apiRequest('/profile', profileSchema, { signal })
