import { ArrowUp, Check, Heart, Plus, X, type LucideIcon } from 'lucide-react'
import type { CSSProperties } from 'react'
import { cn } from '@/shared/lib/cn'
import type { SwipeCommand } from '../model/keyboard'

interface SwipeActionsProps {
  disabled: boolean
  inWatchlist: boolean
  onCommand: (command: SwipeCommand) => void
}

interface ActionDef {
  command: SwipeCommand
  label: string
  shortcut: string
  Icon: LucideIcon
  size: 'wide' | 'narrow'
  tone: string
}

const actions: ActionDef[] = [
  { command: 'dislike', label: 'Beğenmedim', shortcut: 'ArrowLeft', Icon: X, size: 'wide', tone: 'border-dislike/50 bg-dislike/12 text-[#ff7a7e] shadow-[0_10px_34px_-12px_rgb(229_72_77/0.6)] hover:bg-dislike/20' },
  { command: 'skip', label: 'İzlemedim, geç', shortcut: 'ArrowUp', Icon: ArrowUp, size: 'narrow', tone: 'border-line-strong bg-surface-raised/80 text-fg hover:bg-surface-raised' },
  { command: 'watchlist', label: 'İzleyeceklerime ekle', shortcut: '+', Icon: Plus, size: 'narrow', tone: 'border-watchlist/45 bg-watchlist/14 text-[#79aaff] shadow-[0_10px_34px_-14px_rgb(76_141_255/0.55)] hover:bg-watchlist/22' },
  { command: 'like', label: 'Beğendim', shortcut: 'ArrowRight', Icon: Heart, size: 'wide', tone: 'border-like/50 bg-like/14 text-[#62dfa2] shadow-[0_10px_34px_-12px_rgb(63_191_127/0.6)] hover:bg-like/22' },
]

/** Visible counterpart of the gestures; highlights itself as a drag approaches its threshold. */
export function SwipeActions({ disabled, inWatchlist, onCommand }: SwipeActionsProps) {
  return (
    <div className="flex items-center justify-center gap-3 sm:gap-4" role="group" aria-label="Karar">
      {actions.map(({ command, label, shortcut, Icon, size, tone }) => {
        const pressed = command === 'watchlist' ? inWatchlist : undefined
        const ActiveIcon = command === 'watchlist' && inWatchlist ? Check : Icon
        return (
          <button
            key={command}
            type="button"
            disabled={disabled}
            onClick={() => onCommand(command)}
            aria-label={command === 'watchlist' && inWatchlist ? 'İzleyeceklerimden çıkar' : label}
            aria-pressed={pressed}
            aria-keyshortcuts={shortcut}
            style={{ '--armed': `var(--armed-${command}, 0)` } as CSSProperties}
            className={cn(
              'grid place-items-center rounded-[22px] border backdrop-blur-md',
              'transition-[transform,background-color,border-color,opacity] duration-(--motion-fast) ease-standard',
              'scale-[calc(1+0.07*var(--armed))] active:scale-95 disabled:opacity-40',
              size === 'wide' ? 'h-16 w-[5.25rem] sm:h-[4.25rem] sm:w-[6.25rem]' : 'h-14 w-16 sm:h-[4.25rem] sm:w-[5.25rem]',
              tone,
              pressed && 'border-watchlist bg-watchlist/30 text-[#a9c8ff]',
            )}
          >
            <ActiveIcon
              aria-hidden
              className={cn(size === 'wide' ? 'size-7' : 'size-6', command === 'like' && 'fill-current')}
              strokeWidth={command === 'dislike' ? 2.5 : 2}
            />
          </button>
        )
      })}
    </div>
  )
}
