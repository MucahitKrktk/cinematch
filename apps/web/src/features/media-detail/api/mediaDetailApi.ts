import { z } from 'zod'
import { mediaTypeSchema, ratingSchema } from '@/entities/media/model'
import { confidenceSchema, reasonSchema, recommendedMediaSchema } from '@/entities/recommendation/model'
import { interactionStateSchema } from '@/features/interactions/api/interactionsApi'
import { apiRequest } from '@/shared/api/httpClient'

export const creditRoleSchema = z.enum(['Cast', 'Director', 'Writer', 'Creator', 'Producer', 'Composer'])

export const mediaDetailSchema = z.object({
  id: z.string().uuid(),
  type: mediaTypeSchema,
  title: z.string(),
  originalTitle: z.string().nullable(),
  overview: z.string().nullable(),
  tagline: z.string().nullable(),
  year: z.number().int().nullable(),
  releaseDate: z.string().nullable(),
  runtimeMinutes: z.number().int().nullable(),
  genres: z.array(z.string()),
  countries: z.array(z.string()),
  originalLanguage: z.string().nullable(),
  status: z.string().nullable(),
  posterUrl: z.string().url().nullable(),
  posterSmallUrl: z.string().url().nullable(),
  backdropUrl: z.string().url().nullable(),
  backdropSmallUrl: z.string().url().nullable(),
  rating: ratingSchema.nullable(),
  voteCount: z.number().int().nullable(),
  credits: z.array(
    z.object({
      personId: z.string().uuid(),
      name: z.string(),
      role: creditRoleSchema,
      character: z.string().nullable(),
      profileUrl: z.string().url().nullable(),
    }),
  ),
  externalIds: z.array(z.object({ provider: z.string(), externalId: z.string() })),
  match: z.object({ matchPercent: z.number().int(), confidence: confidenceSchema, reason: reasonSchema }),
  userState: interactionStateSchema.nullable(),
  detailsComplete: z.boolean(),
})

const availabilitySchema = z.object({
  status: z.enum(['NotConfigured', 'Available', 'NoOffers', 'Unavailable']),
  countryCode: z.string(),
  offers: z.array(
    z.object({ service: z.string(), type: z.string(), url: z.string().url().nullable(), logoUrl: z.string().url().nullable() }),
  ),
  /** The data source's own page listing every option (TMDB, powered by JustWatch); null when not given. */
  infoUrl: z.string().url().nullable(),
})

const trailerSchema = z.object({
  status: z.enum(['NotConfigured', 'Available', 'None', 'Unavailable']),
  /** YouTube video id; the API only passes ids in YouTube's own alphabet, re-checked here before it reaches a URL. */
  youTubeKey: z.string().regex(/^[A-Za-z0-9_-]{6,20}$/).nullable(),
  name: z.string().nullable(),
  language: z.string().nullable(),
})

export type Trailer = z.infer<typeof trailerSchema>
export type MediaDetail = z.infer<typeof mediaDetailSchema>
export type Credit = MediaDetail['credits'][number]
export type Availability = z.infer<typeof availabilitySchema>

export const mediaDetailKeys = {
  all: ['media'] as const,
  detail: (id: string, viewer: string) => [...mediaDetailKeys.all, id, viewer] as const,
  similar: (id: string, viewer: string) => [...mediaDetailKeys.all, id, viewer, 'similar'] as const,
  trailer: (id: string) => [...mediaDetailKeys.all, id, 'trailer'] as const,
  availability: (id: string, country: string) => [...mediaDetailKeys.all, id, 'availability', country] as const,
}

export const fetchMediaDetail = (id: string, signal?: AbortSignal) =>
  apiRequest(`/media/${encodeURIComponent(id)}`, mediaDetailSchema, { signal })

export const fetchSimilar = (id: string, signal?: AbortSignal) =>
  apiRequest(`/media/${encodeURIComponent(id)}/similar?limit=12`, z.array(recommendedMediaSchema), { signal })

export const fetchAvailability = (id: string, country: string, signal?: AbortSignal) =>
  apiRequest(`/media/${encodeURIComponent(id)}/availability?country=${country}`, availabilitySchema, { signal })

export const fetchTrailer = (id: string, signal?: AbortSignal) =>
  apiRequest(`/media/${encodeURIComponent(id)}/trailer`, trailerSchema, { signal })
