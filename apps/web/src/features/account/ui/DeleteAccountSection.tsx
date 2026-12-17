import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { Trash2 } from 'lucide-react'
import { useRef, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useSession } from '@/features/auth/model/useSession'
import { useSignOut } from '@/features/auth/model/useSignOut'
import { PasswordField } from '@/features/auth/ui/PasswordField'
import { clearRecentSearches } from '@/features/search/model/recentSearches'
import { Button } from '@/shared/ui/Button'
import { Dialog } from '@/shared/ui/Dialog'
import { FormAlert } from '@/shared/ui/FormAlert'
import { deleteAccount } from '../api/accountApi'
import { toAccountError } from '../model/accountErrors'
import { deleteAccountSchema, type DeleteAccountValues } from '../model/accountSchemas'
import { SettingsSection } from './SettingsSection'

const dangerButton = 'border-dislike/50 bg-dislike/15 text-[#f4a3a6] hover:border-dislike/70 hover:bg-dislike/25 light:text-[#b42328]'

export function DeleteAccountSection() {
  const [open, setOpen] = useState(false)
  return (
    <SettingsSection
      danger
      title="Hesabı sil"
      description="Hesabını ve ona bağlı her şeyi kalıcı olarak siler: kütüphanen, puanların, listelerin, takiplerin ve geçmişin. Bu işlem geri alınamaz."
    >
      <Button variant="secondary" className={dangerButton} onClick={() => setOpen(true)}>
        <Trash2 aria-hidden /> Hesabımı sil
      </Button>
      <DeleteAccountDialog open={open} onClose={() => setOpen(false)} />
    </SettingsSection>
  )
}

function DeleteAccountDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const passwordRef = useRef<HTMLInputElement>(null)
  return (
    <Dialog
      open={open}
      onClose={onClose}
      initialFocus={passwordRef}
      title="Hesabını silmek üzeresin"
      description="Bu işlem kalıcıdır; verilerin geri getirilemez. İstersen önce verilerini indirebilirsin."
    >
      {/* Remounted per opening, so a cancelled attempt never leaves a typed password behind. */}
      {open && <DeleteForm onClose={onClose} passwordRef={passwordRef} />}
    </Dialog>
  )
}

function DeleteForm({ onClose, passwordRef }: { onClose: () => void; passwordRef: React.RefObject<HTMLInputElement | null> }) {
  const signOut = useSignOut()
  const session = useSession()
  const viewerId = session.status === 'authenticated' ? session.user.id : null
  const { register, handleSubmit, formState } = useForm<DeleteAccountValues>({ resolver: zodResolver(deleteAccountSchema) })
  const { ref, ...passwordField } = register('password')
  // The account no longer exists: forget what this device kept for it and sign out the usual way.
  const mutation = useMutation({
    mutationFn: (values: DeleteAccountValues) => deleteAccount(values.password),
    onSuccess: () => {
      if (viewerId) clearRecentSearches(viewerId)
      void signOut()
    },
  })
  const error = mutation.error ? toAccountError(mutation.error) : null

  return (
    <form noValidate onSubmit={handleSubmit((values) => mutation.mutate(values))} className="space-y-5">
      {error && !error.fields.password && <FormAlert>{error.message}</FormAlert>}
      <PasswordField
        label="Onaylamak için şifreni gir"
        autoComplete="current-password"
        error={formState.errors.password?.message ?? error?.fields.password}
        {...passwordField}
        ref={(node: HTMLInputElement | null) => {
          ref(node)
          passwordRef.current = node
        }}
      />
      <div className="flex flex-wrap justify-end gap-2.5">
        <Button variant="ghost" onClick={onClose} disabled={mutation.isPending}>
          Vazgeç
        </Button>
        <Button type="submit" variant="secondary" className={dangerButton} disabled={mutation.isPending}>
          {mutation.isPending ? 'Siliniyor…' : 'Hesabımı kalıcı olarak sil'}
        </Button>
      </div>
    </form>
  )
}
