import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link } from 'react-router'
import { toAccountError } from '@/features/account/model/accountErrors'
import { routes } from '@/shared/config/routes'
import { Button } from '@/shared/ui/Button'
import { FormAlert } from '@/shared/ui/FormAlert'
import { TextField } from '@/shared/ui/TextField'
import { forgotPassword } from '../api/authApi'
import { forgotPasswordSchema, type ForgotPasswordValues } from '../model/authSchemas'
import { AuthLayout } from './AuthLayout'

export function ForgotPasswordPage() {
  const { register, handleSubmit, formState } = useForm<ForgotPasswordValues>({ resolver: zodResolver(forgotPasswordSchema) })
  const mutation = useMutation({ mutationFn: (values: ForgotPasswordValues) => forgotPassword(values.email) })
  const error = mutation.error ? toAccountError(mutation.error) : null

  return (
    <AuthLayout
      eyebrow="Hesabına geri dön"
      title={
        <>
          Şifreni <em className="font-medium text-emphasis">yenile.</em>
        </>
      }
      description="Hesabının e-posta adresini yaz; şifreni yenilemen için tek kullanımlık bir bağlantı gönderelim."
    >
      {mutation.isSuccess ? (
        // The same text whether or not the address has an account: the page must never reveal which addresses are registered.
        <div className="flex flex-col gap-6">
          <FormAlert tone="info">
            Bu e-posta adresiyle kayıtlı bir hesap varsa şifre sıfırlama bağlantısını gönderdik. Gelen kutunu ve spam klasörünü kontrol et; bağlantı
            60 dakika geçerlidir.
          </FormAlert>
          <Link to={routes.login} className="self-start rounded text-[14px] font-medium text-fg underline-offset-4 hover:underline">
            Girişe dön
          </Link>
        </div>
      ) : (
        <>
          <form noValidate onSubmit={handleSubmit((values) => mutation.mutate(values))} className="flex flex-col gap-5">
            {error && <FormAlert>{error.message}</FormAlert>}
            <TextField
              label="E-posta"
              type="email"
              autoComplete="email"
              inputMode="email"
              autoFocus
              error={formState.errors.email?.message}
              {...register('email')}
            />
            <Button type="submit" variant="primary" className="mt-2 w-full" disabled={mutation.isPending}>
              {mutation.isPending ? 'Gönderiliyor…' : 'Bağlantı gönder'}
            </Button>
          </form>
          <p className="mt-8 text-[14px] text-fg-muted">
            Şifreni hatırladın mı?{' '}
            <Link to={routes.login} className="rounded font-medium text-fg underline-offset-4 hover:underline">
              Giriş yap
            </Link>
          </p>
        </>
      )}
    </AuthLayout>
  )
}
