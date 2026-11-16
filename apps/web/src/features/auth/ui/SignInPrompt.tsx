import { useEffect } from 'react'
import { Link, useLocation } from 'react-router'
import { routes } from '@/shared/config/routes'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { Dialog } from '@/shared/ui/Dialog'
import { loginPathFor } from '../model/returnTo'
import { dismissSignInPrompt, useSignInPrompt } from '../model/signInPrompt'

/**
 * Shown when a guest uses a members-only control (save, like, rate, add to a list). It says what the account is for
 * and offers both ways in; either one returns to this page afterwards. Dismissing leaves the guest browsing.
 */
export function SignInPromptHost() {
  const reason = useSignInPrompt()
  const location = useLocation()
  const here = location.pathname + location.search

  // A navigation (including the two links below) closes it.
  useEffect(() => dismissSignInPrompt, [here])

  return (
    <Dialog open={reason !== null} onClose={dismissSignInPrompt} title={reason?.title ?? ''} description={reason?.body}>
      <div className="flex flex-col gap-2.5">
        <Link
          to={here === '/' ? routes.register : `${routes.register}?returnTo=${encodeURIComponent(here)}`}
          className={buttonVariants({ variant: 'primary', className: 'w-full' })}
        >
          Ücretsiz hesap oluştur
        </Link>
        <Link to={loginPathFor(here)} className={buttonVariants({ variant: 'secondary', className: 'w-full border-line-strong bg-surface text-fg' })}>
          Giriş yap
        </Link>
        <button type="button" onClick={dismissSignInPrompt} className="mt-1 self-center rounded-md px-3 py-2 text-[13.5px] text-fg-muted hover:text-fg">
          Şimdilik göz atmaya devam et
        </button>
      </div>
    </Dialog>
  )
}
