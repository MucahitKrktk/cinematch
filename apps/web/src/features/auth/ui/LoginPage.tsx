import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link, useSearchParams } from 'react-router'
import { routes } from '@/shared/config/routes'
import { Button } from '@/shared/ui/Button'
import { FormAlert } from '@/shared/ui/FormAlert'
import { TextField } from '@/shared/ui/TextField'
import { login } from '../api/authApi'
import { toAuthError } from '../model/authErrors'
import { loginSchema, type LoginValues } from '../model/authSchemas'
import { signIn } from '../model/sessionStore'
import { useSession } from '../model/useSession'
import { AuthLayout } from './AuthLayout'
import { PasswordField } from './PasswordField'

export function LoginPage() {
  const session = useSession()
  const [params] = useSearchParams()
  const { register, handleSubmit, formState } = useForm<LoginValues>({ resolver: zodResolver(loginSchema) })
  // Redirect after success is handled by the GuestOnly route guard.
  const mutation = useMutation({ mutationFn: login, onSuccess: signIn })
  const serverError = mutation.error ? toAuthError(mutation.error, 'login') : null
  const expired = session.status === 'anonymous' && session.reason === 'expired'
  const returnTo = params.get('returnTo')
  const passwordWasReset = params.get('reset') === '1'

  return (
    <AuthLayout
      eyebrow="Tekrar hoş geldin"
      title={
        <>
          Kaldığın yerden <em className="font-medium text-emphasis">devam et.</em>
        </>
      }
      description="Önerilerin, listelerin ve zevk profilin seni bekliyor."
    >
      <form noValidate onSubmit={handleSubmit((values) => mutation.mutate(values))} className="flex flex-col gap-5">
        {passwordWasReset && !serverError && <FormAlert tone="info">Şifren güncellendi. Yeni şifrenle giriş yapabilirsin.</FormAlert>}
        {expired && !serverError && <FormAlert tone="info">Oturumun sona erdi. Devam etmek için tekrar giriş yap.</FormAlert>}
        {serverError && <FormAlert>{serverError.message}</FormAlert>}

        <TextField
          label="E-posta"
          type="email"
          autoComplete="email"
          inputMode="email"
          autoFocus
          error={formState.errors.email?.message}
          {...register('email')}
        />
        <PasswordField
          label="Şifre"
          autoComplete="current-password"
          error={formState.errors.password?.message}
          {...register('password')}
        />
        <Link to={routes.forgotPassword} className="-mt-2 self-start rounded text-[13px] text-fg-muted underline-offset-4 hover:text-fg hover:underline">
          Şifreni mi unuttun?
        </Link>

        <Button type="submit" variant="primary" className="mt-2 w-full" disabled={mutation.isPending}>
          {mutation.isPending ? 'Giriş yapılıyor…' : 'Giriş yap'}
        </Button>
      </form>

      <p className="mt-8 text-[14px] text-fg-muted">
        Hesabın yok mu?{' '}
        <Link
          to={returnTo ? `${routes.register}?returnTo=${encodeURIComponent(returnTo)}` : routes.register}
          className="rounded font-medium text-fg underline-offset-4 hover:underline"
        >
          Kayıt ol
        </Link>
      </p>
    </AuthLayout>
  )
}
