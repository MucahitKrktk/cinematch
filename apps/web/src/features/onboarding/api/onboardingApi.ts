import { z } from 'zod'
import { userSchema } from '@/features/auth/api/authApi'
import { mediaSummarySchema } from '@/entities/media/model'
import { apiRequest } from '@/shared/api/httpClient'
import type { OnboardingSelection } from '../model/selection'

export const onboardingQueryKeys = {
  catalog: ['onboarding', 'catalog'] as const,
}

export const fetchOnboardingCatalog = (signal?: AbortSignal) =>
  apiRequest('/onboarding/catalog', z.array(mediaSummarySchema), { signal })

export const completeOnboarding = (selections: OnboardingSelection[]) =>
  apiRequest('/onboarding/complete', userSchema, { method: 'POST', body: { selections } })
