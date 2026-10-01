import { Moon, Sun } from 'lucide-react'
import { cn } from '@/shared/lib/cn'
import { useTheme, type Theme } from './themeContext'

const options: { value: Theme; label: string; Icon: typeof Sun }[] = [
  { value: 'light', label: 'Açık tema', Icon: Sun },
  { value: 'dark', label: 'Koyu tema', Icon: Moon },
]

export function ThemeToggle() {
  const { theme, setTheme } = useTheme()

  return (
    <div role="radiogroup" aria-label="Tema" className="flex h-10 items-center gap-0.5 rounded-full border border-line bg-surface p-1">
      {options.map(({ value, label, Icon }) => {
        const active = theme === value
        return (
          <button
            key={value}
            type="button"
            role="radio"
            aria-checked={active}
            aria-label={label}
            onClick={() => setTheme(value)}
            className={cn(
              'grid size-8 place-items-center rounded-full transition-colors duration-(--motion-fast) ease-standard',
              active ? 'bg-surface-raised text-fg shadow-[inset_0_0_0_1px_var(--line-strong)]' : 'text-fg-subtle hover:text-fg',
            )}
          >
            <Icon aria-hidden className={cn('size-4', active && value === 'dark' && 'fill-current')} />
          </button>
        )
      })}
    </div>
  )
}
