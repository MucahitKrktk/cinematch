import { ChevronRight, UserRound } from 'lucide-react'
import { Link, useLocation } from 'react-router'
import { useSession } from '@/features/auth/model/useSession'
import { loginPathFor } from '@/features/auth/model/returnTo'
import { AccountMenu } from '@/features/auth/ui/AccountMenu'

export function UserMenu() {
  const session = useSession()
  const location = useLocation()

  if (session.status === 'authenticated') return <AccountMenu user={session.user} />

  return (
    <Link
      to={loginPathFor(location.pathname + location.search)}
      aria-label="Giriş yap" // the visible text is hidden on narrow screens
      className="flex items-center gap-3 rounded-full py-1 pr-1 pl-1 transition-colors duration-(--motion-fast) hover:bg-overlay-hover sm:pr-3"
    >
      <span className="grid size-11 place-items-center rounded-full border border-line-strong bg-surface-raised">
        <UserRound aria-hidden className="size-5 text-fg-muted" strokeWidth={1.75} />
      </span>
      <span className="hidden flex-col leading-tight sm:flex">
        <span className="text-[12px] text-fg-muted">Merhaba</span>
        <span className="inline-flex items-center gap-0.5 text-[15px] font-semibold text-fg">
          Giriş yap <ChevronRight aria-hidden className="size-4 text-fg-muted" />
        </span>
      </span>
    </Link>
  )
}
