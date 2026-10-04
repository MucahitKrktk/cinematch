import { ArrowLeft, ArrowRight, ArrowUp } from 'lucide-react'

const keys = [
  { Icon: ArrowLeft, label: 'Sol ok: ilgimi çekmedi' },
  { Icon: ArrowRight, label: 'Sağ ok: ilgimi çekti' },
  { Icon: ArrowUp, label: 'Yukarı ok: izleme listesine ekle' },
]

export function KeyboardHints() {
  return (
    <div className="hidden flex-col items-center gap-3 lg:flex">
      <p className="text-[13.5px] text-fg-muted">Klavye ile de kullanabilirsin</p>
      <ul className="flex gap-2.5">
        {keys.map(({ Icon, label }) => (
          <li key={label}>
            <kbd className="grid h-10 w-11 place-items-center rounded-lg border border-line-strong bg-surface/60 text-fg-muted backdrop-blur-md">
              <Icon aria-hidden className="size-4" />
              <span className="sr-only">{label}</span>
            </kbd>
          </li>
        ))}
      </ul>
    </div>
  )
}
