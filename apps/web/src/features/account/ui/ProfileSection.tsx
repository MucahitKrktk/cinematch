import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import type { User } from '@/features/auth/api/authApi'
import { updateUser } from '@/features/auth/model/sessionStore'
import { Button } from '@/shared/ui/Button'
import { FormAlert } from '@/shared/ui/FormAlert'
import { TextField } from '@/shared/ui/TextField'
import { updateProfile } from '../api/accountApi'
import { toAccountError } from '../model/accountErrors'
import { profileSchema, type ProfileValues } from '../model/accountSchemas'
import { SettingsSection } from './SettingsSection'

export function ProfileSection({ user }: { user: User }) {
  const queryClient = useQueryClient()
  const { register, handleSubmit, formState, reset } = useForm<ProfileValues>({
    resolver: zodResolver(profileSchema),
    defaultValues: { displayName: user.displayName },
  })
  const mutation = useMutation({
    mutationFn: (values: ProfileValues) => updateProfile(values.displayName),
    onSuccess: (updated) => {
      updateUser(updated)
      reset({ displayName: updated.displayName }) // the saved name is the new baseline
      // The name shows on the profile, in follow lists and in people search.
      void queryClient.invalidateQueries()
    },
  })
  const error = mutation.error ? toAccountError(mutation.error) : null

  return (
    <SettingsSection title="Profil" description="Adın, seni takip edebilecek diğer üyelere görünen tek bilgidir.">
      <form noValidate onSubmit={handleSubmit((values) => mutation.mutate(values))} className="flex max-w-md flex-col gap-5">
        {error && <FormAlert>{error.message}</FormAlert>}
        {mutation.isSuccess && !formState.isDirty && <FormAlert tone="info">Adın güncellendi.</FormAlert>}
        <TextField
          label="Görünen ad"
          autoComplete="nickname"
          maxLength={50}
          error={formState.errors.displayName?.message ?? error?.fields.displayName}
          {...register('displayName')}
        />
        <TextField label="E-posta" value={user.email} readOnly aria-readonly hint="E-posta adresi değiştirilemez." />
        <Button
          type="submit"
          variant="secondary"
          className="self-start border-line-strong bg-surface text-fg"
          disabled={mutation.isPending || !formState.isDirty}
        >
          {mutation.isPending ? 'Kaydediliyor…' : 'Kaydet'}
        </Button>
      </form>
    </SettingsSection>
  )
}
