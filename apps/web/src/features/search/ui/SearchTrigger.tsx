import { Search } from 'lucide-react'
import { cn } from '@/shared/lib/cn'
import { useSearchPalette } from '../model/searchPalette'

const isMac = typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform)

/** Top-bar entry point (same look as before); desktop and mobile both open the one search palette. */
export function SearchTrigger({ className }: { className?: string }) {
  const palette = useSearchPalette()

  return (
    <button
      type="button"
      onClick={() => palette.open()}
      aria-haspopup="dialog"
      aria-keyshortcuts={isMac ? 'Meta+K' : 'Control+K'}
      className={cn(
        'relative flex h-11 w-full max-w-[480px] items-center rounded-full border border-line bg-glass pr-16 pl-10 text-left text-[14px] text-fg-subtle backdrop-blur-xl sm:pl-5',
        'transition-[border-color,background-color] duration-(--motion-fast) ease-standard hover:border-line-strong',
        className,
      )}
    >
      <Search aria-hidden className="pointer-events-none absolute top-1/2 left-4 size-4 -translate-y-1/2 sm:hidden" />
      <span className="truncate">Film, dizi, oyuncu, yönetmen ara...</span>
      <kbd className="pointer-events-none absolute top-1/2 right-3 hidden -translate-y-1/2 items-center gap-1 rounded-md bg-overlay-active px-2 py-1 font-sans text-[11px] text-fg-muted sm:inline-flex">
        {isMac ? '⌘' : 'Ctrl'} K
      </kbd>
    </button>
  )
}
