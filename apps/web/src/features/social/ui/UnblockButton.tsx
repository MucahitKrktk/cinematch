import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Button } from '@/shared/ui/Button'
import { unblockUser } from '../api/socialApi'

export function UnblockButton({ user }: { user: { id: string; displayName: string } }) {
  const queryClient = useQueryClient()
  const unblock = useMutation({ mutationFn: () => unblockUser(user.id), onSuccess: () => queryClient.invalidateQueries() })
  return (
    <span className="inline-flex flex-col items-end gap-1">
      <Button
        variant="secondary"
        size="sm"
        className="border-line-strong bg-surface text-fg"
        disabled={unblock.isPending}
        aria-label={`${user.displayName} engelini kaldır`}
        onClick={() => unblock.mutate()}
      >
        {unblock.isPending ? 'Kaldırılıyor…' : 'Engeli kaldır'}
      </Button>
      {unblock.isError && <span role="alert" className="text-[12px] text-[#f08b8e] light:text-[#b42328]">Kaldırılamadı. Tekrar dene.</span>}
    </span>
  )
}
