import { LogoMark } from '@/shared/ui/Logo'

/** Brief closing beat before entering the app. */
export function OnboardingFinish() {
  return (
    <div role="status" className="grid min-h-dvh place-items-center px-(--gutter)">
      <div className="flex max-w-xl flex-col items-center text-center">
        <LogoMark className="size-9 animate-fade-in text-fg-muted" />
        <p className="mt-8 animate-rise-in font-display text-display font-semibold text-fg">
          Film zevkini <em className="font-medium text-emphasis">tanımaya başladık.</em>
        </p>
        <p className="mt-5 animate-fade-in text-[15px] text-fg-muted [animation-delay:240ms]">Önerilerin hazırlanıyor…</p>
      </div>
    </div>
  )
}
