import { QueryClient } from '@tanstack/react-query'
import { ApiError } from '@/shared/api/httpClient'

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 60_000,
      refetchOnWindowFocus: false,
      // Offline, TanStack would pause queries and leave skeletons up indefinitely; failing instead shows each
      // screen's error state with "Tekrar dene", and reconnecting still refetches.
      networkMode: 'always',
      // Client errors (4xx) will not succeed on retry.
      retry: (failureCount, error) =>
        !(error instanceof ApiError && error.status >= 400 && error.status < 500) && failureCount < 2,
    },
  },
})
