import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { PasswordField } from '@/features/auth/ui/PasswordField'
import { Button } from '@/shared/ui/Button'
import { FormAlert } from '@/shared/ui/FormAlert'
import { changePassword } from '../api/accountApi'
import { toAccountError } from '../model/accountErrors'
import { changePasswordSchema, type ChangePasswordValues } from '../model/accountSchemas'
import { SettingsSection } from './SettingsSection'

export function PasswordSection() {
  const { register, handleSubmit, formState, reset } = useForm<ChangePasswordValues>({ resolver: zodResolver(changePasswordSchema) })
  const mutation = useMutation({
    mutationFn: (values: ChangePasswordValues) => changePassword({ currentPassword: values.currentPassword, newPassword: values.newPassword }),
    onSuccess: () => reset(),
  })
  const error = mutation.error ? toAccountError(mutation.error) : null
  const fieldError = (field: keyof ChangePasswordValues) => formState.errors[field]?.message ?? (field === 'confirm' ? undefined : error?.fields[field])

  return (
    <SettingsSection title="Şifre" description="Şifreni değiştirdiğinde bu cihazdaki oturumun açık kalır; diğer tüm cihazlardaki oturumların kapatılır.">
      <form noValidate onSubmit={handleSubmit((values) => mutation.mutate(values))} className="flex max-w-md flex-col gap-5">
        {error && <FormAlert>{error.message}</FormAlert>}
        {mutation.isSuccess && <FormAlert tone="info">Şifren değiştirildi. Diğer cihazlardaki oturumlar kapatıldı.</FormAlert>}
        <PasswordField label="Mevcut şifre" autoComplete="current-password" error={fieldError('currentPassword')} {...register('currentPassword')} />
        <PasswordField
          label="Yeni şifre"
          autoComplete="new-password"
          hint="En az 8 karakter; bir harf ve bir rakam."
          error={fieldError('newPassword')}
          {...register('newPassword')}
        />
        <PasswordField label="Yeni şifre (tekrar)" autoComplete="new-password" error={fieldError('confirm')} {...register('confirm')} />
        <Button type="submit" variant="secondary" className="self-start border-line-strong bg-surface text-fg" disabled={mutation.isPending}>
          {mutation.isPending ? 'Değiştiriliyor…' : 'Şifreyi değiştir'}
        </Button>
      </form>
    </SettingsSection>
  )
}
