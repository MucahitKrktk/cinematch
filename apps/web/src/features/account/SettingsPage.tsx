import { useSession } from '@/features/auth/model/useSession'
import { BlockedSection } from './ui/BlockedSection'
import { DataSection } from './ui/DataSection'
import { DeleteAccountSection } from './ui/DeleteAccountSection'
import { PasswordSection } from './ui/PasswordSection'
import { ProfileSection } from './ui/ProfileSection'

/** "Ayarlar": the signed-in member's own account — name, password, a copy of their data, and deletion. */
export function SettingsPage() {
  const session = useSession()
  // The route sits behind RequireAuth; this only narrows the type (and renders nothing while a sign-out is in flight).
  if (session.status !== 'authenticated') return null

  return (
    <div className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <header className="animate-rise-in">
        <p className="text-eyebrow font-medium text-fg-muted uppercase">Ayarlar</p>
        <h1 className="mt-4 font-display text-display font-semibold text-fg">
          Hesabın <em className="font-medium text-emphasis">sende.</em>
        </h1>
        <p className="mt-4 max-w-xl text-[16px] text-fg-muted">Bilgilerini güncelle, şifreni değiştir, verilerini indir ya da hesabını kaldır.</p>
      </header>

      <div className="mt-9 flex max-w-2xl flex-col gap-5">
        <ProfileSection user={session.user} />
        <PasswordSection />
        <BlockedSection />
        <DataSection />
        <DeleteAccountSection />
      </div>
    </div>
  )
}
