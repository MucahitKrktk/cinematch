import { Link } from 'react-router'

interface ShareRow {
  key: string
  label: string
  share: number
  href?: string
}

/** Quiet horizontal distribution: thin bars relative to the strongest row, no percentages pretending precision. */
export function ShareBars({ rows, label }: { rows: ShareRow[]; label: string }) {
  const max = Math.max(...rows.map((r) => r.share), 0.0001)
  return (
    <ul aria-label={label} className="space-y-3">
      {rows.map((row) => {
        const content = (
          <>
            <span className="w-28 shrink-0 truncate text-[14px] text-fg sm:w-32">{row.label}</span>
            <span className="relative h-1.5 flex-1 overflow-hidden rounded-full bg-line">
              <span
                className="absolute inset-y-0 left-0 rounded-full bg-[linear-gradient(90deg,var(--color-emphasis),var(--color-cream))] transition-[width] duration-(--motion-slow) ease-emphasized"
                style={{ width: `${Math.max(row.share > 0 ? 4 : 0, (row.share / max) * 100)}%` }}
              />
            </span>
          </>
        )
        return (
          <li key={row.key}>
            {row.href && row.share > 0 ? (
              <Link to={row.href} className="group flex items-center gap-4 rounded-md py-0.5 hover:[&>span:first-child]:text-emphasis">
                {content}
              </Link>
            ) : (
              <div className="flex items-center gap-4 py-0.5 opacity-70">{content}</div>
            )}
          </li>
        )
      })}
    </ul>
  )
}
