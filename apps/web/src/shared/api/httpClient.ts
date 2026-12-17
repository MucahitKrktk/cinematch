import { z } from 'zod'
import { env } from '@/shared/config/env'

const problemSchema = z
  .object({
    title: z.string().optional(),
    detail: z.string().nullish(),
    status: z.number().optional(),
    errors: z.record(z.string(), z.array(z.string())).optional(),
  })
  .passthrough()

export type ProblemDetails = z.infer<typeof problemSchema>

export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails | undefined
  /** From `Retry-After` (429/503): how long the server asks the client to wait. */
  readonly retryAfterSeconds: number | undefined

  constructor(status: number, message: string, problem?: ProblemDetails, retryAfterSeconds?: number) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
    this.retryAfterSeconds = retryAfterSeconds
  }
}

/** `Retry-After` is either delay-seconds or an HTTP date; anything else is ignored. */
export function parseRetryAfter(value: string | null, now = Date.now()): number | undefined {
  if (!value) return undefined
  if (/^\d+$/.test(value.trim())) return Number(value.trim())
  const date = Date.parse(value)
  return Number.isNaN(date) ? undefined : Math.max(0, Math.ceil((date - now) / 1000))
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  body?: unknown
  signal?: AbortSignal | undefined
  /** Send without the access token and never trigger a refresh (used by the auth endpoints themselves). */
  anonymous?: boolean
}

/**
 * Connects the transport to the session without `shared` depending on a feature.
 * The access token lives only in memory; the refresh token is an httpOnly cookie the browser sends itself.
 */
export interface AuthBridge {
  /** Current access token; may refresh first when it is about to expire. */
  getAccessToken: () => string | null | Promise<string | null>
  /** Resolves to a fresh access token, or null when the session is gone. */
  refreshAccessToken: () => Promise<string | null>
}

let authBridge: AuthBridge | undefined

export function connectAuth(bridge: AuthBridge | undefined) {
  authBridge = bridge
}

/**
 * Typed request against the CineMatch API. Responses are validated at the boundary
 * so UI code can trust the shape it receives. A 401 on an authenticated call triggers
 * one token refresh and a single retry.
 */
export async function apiRequest<T>(path: string, schema: z.ZodType<T>, options: RequestOptions = {}): Promise<T> {
  const bridge = options.anonymous ? undefined : authBridge
  const token = (await bridge?.getAccessToken()) ?? null

  let response = await send(path, options, token)
  if (response.status === 401 && bridge && token) {
    const refreshed = await bridge.refreshAccessToken()
    if (refreshed) response = await send(path, options, refreshed)
  }

  return parse(response, path, schema)
}

function send(path: string, { method = 'GET', body, signal }: RequestOptions, accessToken: string | null) {
  return fetch(`${env.VITE_API_BASE_URL}${path}`, {
    method,
    signal: signal ?? null,
    credentials: 'same-origin',
    headers: {
      Accept: 'application/json',
      ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
      ...(accessToken ? { Authorization: `Bearer ${accessToken}` } : {}),
    },
    ...(body === undefined ? {} : { body: JSON.stringify(body) }),
  })
}

async function parse<T>(response: Response, path: string, schema: z.ZodType<T>): Promise<T> {
  const payload: unknown = response.status === 204 ? null : await response.json().catch(() => null)

  if (!response.ok) {
    const problem = problemSchema.safeParse(payload)
    const data = problem.success ? problem.data : undefined
    throw new ApiError(response.status, data?.detail ?? data?.title ?? response.statusText, data, parseRetryAfter(response.headers.get('Retry-After')))
  }

  const parsed = schema.safeParse(payload)
  if (!parsed.success) {
    throw new ApiError(response.status, `Unexpected response shape for ${path}`)
  }
  return parsed.data
}
