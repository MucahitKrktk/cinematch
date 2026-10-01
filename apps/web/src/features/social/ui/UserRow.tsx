import { Link } from 'react-router'
import { initials } from '@/features/auth/model/initials'
import { routes } from '@/shared/config/routes'
import type { UserCard } from '../api/socialApi'
import { followerLabel } from '../model/social'
import { FollowButton } from './FollowButton'

/** A member in a list: initials, name (opens the profile), follower count, follow control. */
export function UserRow({ user }: { user: UserCard }) {
  return (
    <li className="flex animate-fade-in items-center gap-3.5 rounded-card border border-line bg-surface/40 p-3 transition-colors duration-(--motion-base) hover:border-line-strong sm:gap-4 sm:p-3.5">
      <span aria-hidden className="grid size-11 shrink-0 place-items-center rounded-full border border-line-strong bg-surface-raised font-display text-[1.15rem] font-semibold text-fg">
        {initials(user.displayName)}
      </span>
      <span className="min-w-0 flex-1">
        <Link to={routes.user(user.id)} className="block truncate font-display text-[1.25rem] leading-tight font-semibold text-fg hover:text-emphasis">
          {user.displayName}
        </Link>
        <span className="block text-[12.5px] text-fg-muted">{followerLabel(user.followerCount)}</span>
      </span>
      <FollowButton user={user} />
    </li>
  )
}
