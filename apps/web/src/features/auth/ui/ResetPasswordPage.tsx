import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useNavigate } from 'react-router'
import { toAccountError } from '@/features/account/model/accountErrors'
import { routes } from '@/shared/config/routes'
import { Button } from '@/shared/ui/Button'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { FormAlert } from '@/shared/ui/FormAlert'
import { resetPassword } from '../api/authApi'
import { resetPasswordSchema, type ResetPasswordValues } from '../model/authSchemas'
import { readResetToken } from '../model/resetToken'
import { signOut } from '../model/sessionStore'
import { AuthLayout } from './AuthLayout'
import { PasswordField } from './PasswordField'

export function ResetPasswordPage() {
  const navigate = useNavigate()
  const [token] = useState(() => readResetToken(window.location.hash))
  // Once read, the secret leaves the address bar (and so history, bookmarks and screenshots).
  useEffect(() => {
    if (window.location.hash) window.history.replaceState(window.history.state, '', window.location.pathname + window.location.search)
  }, [])

  const { register, handleSubmit, formState } = useForm<ResetPasswordValues>({ resolver: zodResolver(resetPasswordSchema) })
  const mutation = useMutation({
    mutationFn: (values: ResetPasswordValues) => resetPassword({ token: token ?? '', newPassword: values.newPassword }),
    onSuccess: async () => {
      await signOut() // every session ended on the server, this browser's included
      navigate(`${routes.login}?reset=1`, { replace: true })
    },
  })
  const error = mutation.error ? toAccountError(mutation.error) : null
  const linkIsDead = token === null || Boolean(error?.fields.token)

  return (
    <AuthLayout
      eyebrow="Yeni şifre"
      title={
        <>
          Yeni bir <em className="font-medium text-emphasis">başlangıç.</em>
        </>
      }
      description="Hesabın için yeni bir şifre belirle. Kaydettiğinde tüm cihazlardaki oturumların kapanır."
    >
      {linkIsDead ? (
        <div className="flex flex-col items-start gap-5">
          <FormAlert>Bu bağlantı geçersiz ya da süresi dolmuş. Bağlantılar 60 dakika geçerlidir ve yalnızca bir kez kullanılabilir.</FormAlert>
          <Link to={routes.forgotPassword} className={buttonVariants({ variant: 'primary' })}>
            Yeni bağlantı iste
          </Link>
        </div>
      ) : (
        <form noValidate onSubmit={handleSubmit((values) => mutation.mutate(values))} className="flex flex-col gap-5">
          {error && <FormAlert>{error.message}</FormAlert>}
          <PasswordField
            label="Yeni şifre"
            autoComplete="new-password"
            autoFocus
            hint="En az 8 karakter; bir harf ve bir rakam."
            error={formState.errors.newPassword?.message ?? error?.fields.newPassword}
            {...register('newPassword')}
          />
          <PasswordField label="Yeni şifre (tekrar)" autoComplete="new-password" error={formState.errors.confirm?.message} {...register('confirm')} />
          <Button type="submit" variant="primary" className="mt-2 w-full" disabled={mutation.isPending}>
            {mutation.isPending ? 'Kaydediliyor…' : 'Şifreyi kaydet'}
          </Button>
        </form>
      )}
    </AuthLayout>
  )
}
