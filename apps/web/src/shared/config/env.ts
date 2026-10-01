import { z } from 'zod'

const envSchema = z.object({
  VITE_API_BASE_URL: z.string().min(1).default('/api/v1'),
  /** Shown on the privacy page as the address for data requests; the line is omitted when unset. */
  VITE_CONTACT_EMAIL: z
    .string()
    .optional()
    .transform((value) => value?.trim() || undefined),
})

/** Validated client configuration. Only VITE_* variables are exposed to the bundle. */
export const env = envSchema.parse(import.meta.env)
