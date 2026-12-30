import { Hand, Sparkles, Tv, type LucideIcon } from 'lucide-react'
import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { buttonVariants } from '@/shared/ui/buttonVariants'

const steps: readonly { Icon: LucideIcon; title: string; body: string }[] = [
  { Icon: Hand, title: 'Kaydır', body: 'Sağa bana göre, sola değil, yukarı sonra izle.' },
  { Icon: Sparkles, title: 'Seni tanısın', body: 'Beğendiklerini seven insanların neler sevdiğine bakar.' },
  { Icon: Tv, title: 'Bu akşam hazır', body: 'Ne izleyeceğin, neden sana uyduğuyla birlikte önünde.' },
]

/** Why have an account, in three steps: the one promise the app makes, shown to guests right under the hero. */
export function GuestPromise() {
  return (
    <section aria-labelledby="home-promise" className="rounded-[28px] bg-overlay-active p-6 shadow-[inset_0_0_0_1px_var(--line-strong)] sm:p-9">
      <div className="flex flex-col gap-6 lg:flex-row lg:items-end lg:justify-between">
        <div>
          <h2 id="home-promise" className="font-display text-[26px] leading-tight font-semibold text-balance text-fg sm:text-[30px]">
            10 film kaydır, seni tanısın.
          </h2>
          <p className="mt-2 text-[16px] text-fg-muted">Sonra ne izleyeceğini sen aramazsın.</p>
        </div>
        <div className="flex flex-wrap gap-2.5">
          <Link to={`${routes.register}?returnTo=${encodeURIComponent(routes.swipe)}`} className={buttonVariants({ variant: 'primary' })}>
            Kaydırmaya başla
          </Link>
          <Link to={routes.login} className={buttonVariants({ variant: 'ghost' })}>
            Zaten hesabım var
          </Link>
        </div>
      </div>
      <ol className="mt-7 grid gap-5 sm:grid-cols-3">
        {steps.map(({ Icon, title, body }, i) => (
          <li key={title} className="flex gap-3.5">
            <span aria-hidden className="grid size-10 shrink-0 place-items-center rounded-full border border-line-strong text-fg">
              <Icon className="size-[18px]" strokeWidth={1.75} />
            </span>
            <div>
              <h3 className="text-[15.5px] font-semibold text-fg">
                {i + 1}. {title}
              </h3>
              <p className="mt-0.5 text-[14px] leading-snug text-fg-muted">{body}</p>
            </div>
          </li>
        ))}
      </ol>
    </section>
  )
}
