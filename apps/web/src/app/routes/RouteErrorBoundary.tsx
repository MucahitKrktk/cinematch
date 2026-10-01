import { isRouteErrorResponse, useRouteError } from 'react-router'
import { ErrorState } from '@/shared/ui/ErrorState'

export function RouteErrorBoundary() {
  const error = useRouteError()
  const description = isRouteErrorResponse(error) ? `${error.status} ${error.statusText}` : undefined
  if (import.meta.env.DEV) console.error(error)

  return (
    <div className="grid min-h-dvh place-items-center bg-canvas p-6">
      <ErrorState
        title="Beklenmedik bir sorun oluştu."
        {...(description ? { description } : {})}
        onRetry={() => window.location.reload()}
      />
    </div>
  )
}
