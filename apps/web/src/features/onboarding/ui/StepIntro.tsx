import type { ReactNode } from 'react'

export function StepIntro({ eyebrow, title, description }: { eyebrow: string; title: ReactNode; description: string }) {
  return (
    <div className="max-w-2xl">
      <p className="text-eyebrow font-medium text-fg-muted uppercase">{eyebrow}</p>
      <h1 className="mt-4 font-display text-balance text-display font-semibold text-fg">{title}</h1>
      <p className="mt-4 max-w-xl text-[16px] leading-relaxed text-fg-muted">{description}</p>
    </div>
  )
}
