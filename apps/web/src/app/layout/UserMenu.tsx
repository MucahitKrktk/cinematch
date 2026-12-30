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
      className="flex h-11 items-center rounded-full bg-solid px-5 text-[15px] font-semibold text-on-solid transition-opacity duration-(--motion-fast) hover:opacity-90"
    >
      Giriş yap
    </Link>
  )
}
