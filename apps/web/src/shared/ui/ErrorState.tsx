import { RotateCw } from 'lucide-react'
import { Button } from './Button'

interface ErrorStateProps {
  title: string
  description?: string
  onRetry?: () => void
}

export function ErrorState({ title, description, onRetry }: ErrorStateProps) {
  return (
    <div role="alert" className="flex flex-col items-start gap-3 rounded-card border border-line bg-surface/60 p-6">
      <p className="text-[15px] font-medium text-fg">{title}</p>
      {description && <p className="max-w-prose text-sm text-fg-muted">{description}</p>}
      {onRetry && (
        <Button variant="ghost" size="sm" onClick={onRetry} className="-ml-3">
          <RotateCw aria-hidden /> Tekrar dene
        </Button>
      )}
    </div>
  )
}
