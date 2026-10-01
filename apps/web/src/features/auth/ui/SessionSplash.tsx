import { LogoMark } from '@/shared/ui/Logo'

export function SessionSplash() {
  return (
    <div role="status" className="grid min-h-dvh place-items-center bg-canvas">
      <LogoMark className="size-10 animate-pulse text-fg-subtle" />
      <span className="sr-only">Oturum yükleniyor</span>
    </div>
  )
}
