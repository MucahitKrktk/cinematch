import { useQuery } from '@tanstack/react-query'
import { useViewerKey } from '@/features/auth/model/useSession'
import { fetchBlocked, socialKeys } from '@/features/social/api/socialApi'
import { UnblockButton } from '@/features/social/ui/UnblockButton'
import { FormAlert } from '@/shared/ui/FormAlert'
import { Skeleton } from '@/shared/ui/Skeleton'
import { SettingsSection } from './SettingsSection'

export function BlockedSection() {
  const viewer = useViewerKey()
  const query = useQuery({ queryKey: socialKeys.blocked(viewer), queryFn: ({ signal }) => fetchBlocked(signal) })

  return (
    <SettingsSection title="Engellenen üyeler" description="Engellediğin üyelerle birbirinizin yorumlarını, listelerini ve profilini göremezsiniz.">
      {query.isPending ? (
        <Skeleton className="h-11 w-full" />
      ) : query.isError ? (
        <FormAlert>
          Liste şu an yüklenemedi.{' '}
          <button type="button" onClick={() => void query.refetch()} className="underline underline-offset-2">Tekrar dene</button>
        </FormAlert>
      ) : query.data.length === 0 ? (
        <p className="text-[14px] text-fg-subtle">Kimseyi engellemedin.</p>
      ) : (
        <ul className="divide-y divide-line">
          {query.data.map((user) => (
            <li key={user.id} className="flex items-center justify-between gap-4 py-3 first:pt-0 last:pb-0">
              <span className="min-w-0 truncate text-[14.5px] font-medium text-fg">{user.displayName}</span>
              <UnblockButton user={user} />
            </li>
          ))}
        </ul>
      )}
    </SettingsSection>
  )
}
