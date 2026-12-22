import { ArrowLeft, ArrowRight, ArrowUp, Check, Plus, type LucideIcon } from 'lucide-react'
import type { CSSProperties } from 'react'
import { cn } from '@/shared/lib/cn'
import type { Decision } from '../model/gesture'
import type { SwipeCommand } from '../model/keyboard'
import { decisionLook } from '../model/look'

interface SwipeActionsProps {
  disabled: boolean
  inWatchlist: boolean
  onCommand: (command: SwipeCommand) => void
}

/** Laid out where the gestures go: left, up, right. */
const directions: { command: Decision; shortcut: string; Arrow: LucideIcon; tone: string }[] = [
  { command: 'dislike', shortcut: 'ArrowLeft', Arrow: ArrowLeft, tone: 'border-dislike/50 bg-dislike/12 text-[#ff7a7e] hover:bg-dislike/20 light:text-[#b42328]' },
  { command: 'watched', shortcut: 'ArrowUp', Arrow: ArrowUp, tone: 'border-star/45 bg-star/12 text-star hover:bg-star/20 light:text-[#8a5a00]' },
  { command: 'like', shortcut: 'ArrowRight', Arrow: ArrowRight, tone: 'border-like/50 bg-like/14 text-[#62dfa2] hover:bg-like/22 light:text-[#1c7a4b]' },
]

/** Visible counterpart of the gestures; each highlights itself as a drag approaches its threshold. */
export function SwipeActions({ disabled, inWatchlist, onCommand }: SwipeActionsProps) {
  return (
    <div className="flex flex-col items-center gap-2.5" role="group" aria-label="Karar">
      <div className="flex items-stretch justify-center gap-2.5 sm:gap-3">
        {directions.map(({ command, shortcut, Arrow, tone }) => {
          const { Icon, label } = decisionLook[command]
          const arrow = <Arrow aria-hidden className="size-4 opacity-70" />
          return (
            <button
              key={command}
              type="button"
              disabled={disabled}
              onClick={() => onCommand(command)}
              aria-keyshortcuts={shortcut}
              style={{ '--armed': `var(--armed-${command}, 0)` } as CSSProperties}
              className={cn(
                'flex h-16 w-[6.6rem] flex-col items-center justify-center gap-1.5 rounded-[22px] border backdrop-blur-md sm:w-32',
                'transition-[transform,background-color,border-color,opacity] duration-(--motion-fast) ease-standard',
                'scale-[calc(1+0.12*var(--armed))] shadow-[0_0_calc(28px*var(--armed))_currentColor] active:scale-95 disabled:opacity-40',
                tone,
              )}
            >
              <span className="flex items-center gap-2">
                {command !== 'like' && arrow}
                <Icon aria-hidden className="size-5" />
                {command === 'like' && arrow}
              </span>
              <span className="text-[13px] leading-none font-medium text-fg">{label}</span>
            </button>
          )
        })}
      </div>
      {/* Saving for later is not a verdict: it has no direction, only this quieter button. */}
      <button
        type="button"
        disabled={disabled}
        onClick={() => onCommand('watchlist')}
        aria-label={inWatchlist ? 'İzleme listesinden çıkar' : 'İzleme listesine ekle'}
        aria-pressed={inWatchlist}
        className="inline-flex h-9 items-center gap-2 rounded-full px-4 text-[13.5px] font-medium text-fg-muted transition-colors duration-(--motion-fast) hover:bg-watchlist/12 hover:text-fg disabled:opacity-40"
      >
        {inWatchlist ? <Check aria-hidden className="size-4 text-watchlist" /> : <Plus aria-hidden className="size-4 text-watchlist" />}
        {inWatchlist ? 'Listende' : decisionLook.watchlist.label}
      </button>
    </div>
  )
}
