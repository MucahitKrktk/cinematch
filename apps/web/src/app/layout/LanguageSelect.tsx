import { ChevronDown } from 'lucide-react'

/** Only Turkish ships in Phase 1; the control reserves the slot for i18n. */
export function LanguageSelect() {
  return (
    <label className="relative inline-flex items-center">
      <span className="sr-only">Dil</span>
      <select
        defaultValue="tr"
        className="h-9 appearance-none rounded-full bg-transparent py-0 pr-7 pl-3 text-[13px] font-medium text-fg-muted transition-colors duration-(--motion-fast) hover:text-fg focus:outline-none focus-visible:text-fg focus-visible:ring-2 focus-visible:ring-fg-muted/50"
      >
        <option value="tr">TR</option>
      </select>
      <ChevronDown aria-hidden className="pointer-events-none absolute right-2 size-3.5 text-fg-muted" />
    </label>
  )
}
