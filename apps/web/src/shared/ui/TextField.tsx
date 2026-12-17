import { useId, type InputHTMLAttributes, type ReactNode, type Ref } from 'react'
import { cn } from '@/shared/lib/cn'

type TextFieldProps = InputHTMLAttributes<HTMLInputElement> & {
  label: string
  error?: string | undefined
  hint?: string
  /** Trailing control rendered inside the field (e.g. show/hide password). */
  end?: ReactNode
  ref?: Ref<HTMLInputElement>
}

export function TextField({ label, error, hint, end, className, id, ...props }: TextFieldProps) {
  const generatedId = useId()
  const inputId = id ?? generatedId
  const describedBy = [error && `${inputId}-error`, hint && `${inputId}-hint`].filter(Boolean).join(' ') || undefined

  return (
    <div className={cn('flex flex-col gap-2', className)}>
      <label htmlFor={inputId} className="text-[13px] font-medium text-fg-muted">
        {label}
      </label>
      <div className="relative">
        <input
          id={inputId}
          aria-invalid={Boolean(error)}
          aria-describedby={describedBy}
          className={cn(
            'h-12 w-full rounded-control border bg-surface/70 px-4 text-[15px] text-fg backdrop-blur-md',
            'placeholder:text-fg-subtle transition-[border-color,background-color] duration-(--motion-fast) ease-standard',
            'hover:border-line-strong focus:border-fg-muted focus:bg-surface focus:outline-none',
            error ? 'border-dislike/70' : 'border-line',
            end ? 'pr-12' : undefined,
          )}
          {...props}
        />
        {end && <div className="absolute inset-y-0 right-1.5 flex items-center">{end}</div>}
      </div>
      {error ? (
        <p id={`${inputId}-error`} className="text-[12.5px] text-[#f08b8e] light:text-[#b42328]">
          {error}
        </p>
      ) : (
        hint && (
          <p id={`${inputId}-hint`} className="text-[12.5px] text-fg-subtle">
            {hint}
          </p>
        )
      )}
    </div>
  )
}
