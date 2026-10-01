import type { ReactNode } from 'react'

/** Sticky footer carrying the step's primary action; stays reachable on long poster grids. */
export function ActionBar({ status, children }: { status: ReactNode; children: ReactNode }) {
  return (
    <div className="fixed inset-x-0 bottom-0 z-20 border-t border-line bg-canvas/85 backdrop-blur-xl">
      <div className="mx-auto flex max-w-[92rem] items-center justify-between gap-4 px-(--gutter) py-4 pb-[max(1rem,env(safe-area-inset-bottom))]">
        <p className="min-w-0 text-[14px] text-fg-muted" aria-live="polite">
          {status}
        </p>
        <div className="flex shrink-0 items-center gap-2">{children}</div>
      </div>
    </div>
  )
}
