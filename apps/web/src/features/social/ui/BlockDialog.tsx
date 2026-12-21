import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Button } from '@/shared/ui/Button'
import { Dialog } from '@/shared/ui/Dialog'
import { FormAlert } from '@/shared/ui/FormAlert'
import { blockUser } from '../api/socialApi'

interface BlockDialogProps {
  user: { id: string; displayName: string }
  onClose: () => void
}

/** Confirms a block. Afterwards every loaded page is refreshed: the member may appear in any of them. */
export function BlockDialog({ user, onClose }: BlockDialogProps) {
  const queryClient = useQueryClient()
  const block = useMutation({
    mutationFn: () => blockUser(user.id),
    onSuccess: () => {
      onClose()
      return queryClient.invalidateQueries()
    },
  })

  return (
    <Dialog
      open
      onClose={onClose}
      title={`${user.displayName} engellensin mi?`}
      description="Birbirinizin yorumlarını, listelerini ve profilini göremezsiniz; aranızdaki takipler kalkar. Karşı tarafa bildirilmez. Engeli Ayarlar’dan kaldırabilirsin."
    >
      <div className="space-y-5">
        {block.isError && <FormAlert>Engellenemedi. Bağlantını kontrol edip tekrar dene.</FormAlert>}
        <div className="flex justify-end gap-2.5">
          <Button variant="ghost" onClick={onClose} disabled={block.isPending}>Vazgeç</Button>
          <Button variant="primary" disabled={block.isPending} onClick={() => block.mutate()}>
            {block.isPending ? 'Engelleniyor…' : 'Engelle'}
          </Button>
        </div>
      </div>
    </Dialog>
  )
}
