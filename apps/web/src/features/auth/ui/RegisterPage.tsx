import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { Button } from '@/shared/ui/Button'
import { FormAlert } from '@/shared/ui/FormAlert'
import { TextField } from '@/shared/ui/TextField'
import { register as registerAccount } from '../api/authApi'
import { toAuthError } from '../model/authErrors'
import { registerSchema, type RegisterValues } from '../model/authSchemas'
import { signIn } from '../model/sessionStore'
import { AuthLayout } from './AuthLayout'
import { PasswordField } from './PasswordField'

export function RegisterPage() {
  const { register, handleSubmit, formState } = useForm<RegisterValues>({ resolver: zodResolver(registerSchema) })
  // New accounts are routed to onboarding by the route guards.
  const mutation = useMutation({ mutationFn: registerAccount, onSuccess: signIn })
  const serverError = mutation.error ? toAuthError(mutation.error, 'register') : null
  const fieldError = (field: keyof RegisterValues) => formState.errors[field]?.message ?? serverError?.fields[field]

  return (
    <AuthLayout
      eyebrow="CineMatch'e katıl"
      title={
        <>
          Zevkine göre <em className="font-medium text-emphasis">filmler.</em>
        </>
      }
      description="Birkaç filmle başla; ne izleyeceğine karar vermek her seferinde biraz daha kolaylaşsın."
    >
      <form noValidate onSubmit={handleSubmit((values) => mutation.mutate(values))} className="flex flex-col gap-5">
        {serverError && <FormAlert>{serverError.message}</FormAlert>}

        <TextField label="Adın" autoComplete="name" autoFocus error={fieldError('displayName')} {...register('displayName')} />
        <TextField
          label="E-posta"
          type="email"
          autoComplete="email"
          inputMode="email"
          error={fieldError('email')}
          {...register('email')}
        />
        <PasswordField
          label="Şifre"
          autoComplete="new-password"
          hint="En az 8 karakter; bir harf ve bir rakam."
          error={fieldError('password')}
          {...register('password')}
        />

        <Button type="submit" variant="primary" className="mt-2 w-full" disabled={mutation.isPending}>
          {mutation.isPending ? 'Hesap oluşturuluyor…' : 'Hesap oluştur'}
        </Button>
        <p className="text-[12.5px] leading-relaxed text-fg-subtle">
          Hesap oluşturarak{' '}
          <Link to={routes.terms} target="_blank" className="rounded text-fg-muted underline underline-offset-4 hover:text-fg">
            Kullanım Koşulları
          </Link>
          ’nı kabul edersin. Verilerini nasıl işlediğimizi{' '}
          <Link to={routes.privacy} target="_blank" className="rounded text-fg-muted underline underline-offset-4 hover:text-fg">
            Gizlilik Politikası
          </Link>
          ’nda anlatıyoruz.
        </p>
      </form>

      <p className="mt-8 text-[14px] text-fg-muted">
        Zaten hesabın var mı?{' '}
        <Link to={routes.login} className="rounded font-medium text-fg underline-offset-4 hover:underline">
          Giriş yap
        </Link>
      </p>
    </AuthLayout>
  )
}
