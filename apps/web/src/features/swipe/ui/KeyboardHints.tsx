import { ArrowLeft, ArrowRight, ArrowUp } from 'lucide-react'

const keys = [
  { Icon: ArrowLeft, label: 'Sol ok: bana göre değil' },
  { Icon: ArrowUp, label: 'Yukarı ok: sonra izle' },
  { Icon: ArrowRight, label: 'Sağ ok: bana göre' },
]

export function KeyboardHints() {
  return (
    <div className="hidden flex-col items-center gap-3 lg:flex">
      <p className="sr-only">Klavye ile de kullanabilirsin</p>
      <ul className="flex gap-2.5">
        {keys.map(({ Icon, label }) => (
          <li key={label}>
            <kbd className="glass-piece grid h-8 w-10 place-items-center rounded-[10px] text-fg-muted">
              <Icon aria-hidden className="size-4" />
              <span className="sr-only">{label}</span>
            </kbd>
          </li>
        ))}
      </ul>
    </div>
  )
}
