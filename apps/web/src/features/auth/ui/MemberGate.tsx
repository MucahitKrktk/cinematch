import { Bookmark, Flame, ListVideo, Lock, UserRound, UserRoundCheck, type LucideIcon } from 'lucide-react'
import { Link, useLocation } from 'react-router'
import { routes } from '@/shared/config/routes'
import { buttonVariants } from '@/shared/ui/buttonVariants'
import { loginPathFor } from '../model/returnTo'

interface GateCopy {
  icon: LucideIcon
  eyebrow: string
  title: string
  accent: string
  body: string
  points: readonly string[]
}

/** What each members-only area is for. A guest who opens one learns what it does, instead of meeting a bare login form. */
const gates: readonly (GateCopy & { match: (path: string) => boolean })[] = [
  {
    match: (p) => p.startsWith(routes.swipe),
    icon: Flame,
    eyebrow: 'Film Swipe',
    title: 'Kaydırdıkça',
    accent: 'seni tanıyoruz.',
    body: 'Film Swipe her kararını zevk profiline işler; bu yüzden bir hesapla çalışır. Kaydırdıkların kaybolmaz, önerilerin her kartta biraz daha sana benzer.',
    points: ['Sağa kaydır: ilgimi çekti', 'Sola kaydır: ilgimi çekmedi', 'Yukarı kaydır: izleme listeme ekle'],
  },
  {
    match: (p) => p.startsWith('/library'),
    icon: Bookmark,
    eyebrow: 'Kütüphanem',
    title: 'İzlediklerin ve',
    accent: 'izleyeceklerin tek yerde.',
    body: 'Kütüphanen sana özeldir: izleme listen, izlediklerin, favorilerin ve beğendiklerin bir hesapla saklanır ve her cihazında seninle gelir.',
    points: ['İzleme listesi', 'İzlediklerim ve puanlarım', 'Favoriler'],
  },
  {
    match: (p) => p.startsWith(routes.lists),
    icon: ListVideo,
    eyebrow: 'Listelerim',
    title: 'Kendi',
    accent: 'koleksiyonların.',
    body: 'Bir ruh hali, bir yönetmen, bir hafta sonu planı için listeler oluştur; istersen bağlantıyla paylaş.',
    points: ['Sınırsız konu, 100 liste', 'Bağlantıyla paylaşım', 'Film sayfasından tek dokunuşla ekleme'],
  },
  {
    match: (p) => p.startsWith(routes.following) || p.startsWith('/users') || p.startsWith(routes.notifications),
    icon: UserRoundCheck,
    eyebrow: 'Topluluk',
    title: 'Zevkine',
    accent: 'yakın insanlar.',
    body: 'Zevkine güvendiğin üyeleri takip et; yeni yorumlarını akışında ve bildirimlerinde gör.',
    points: ['Üyeleri takip et', 'Yorum akışı', 'Bildirimler'],
  },
  {
    match: (p) => p.startsWith(routes.profile) || p.startsWith(routes.settings),
    icon: UserRound,
    eyebrow: 'Profil',
    title: 'Film DNA’n',
    accent: 'burada şekillenir.',
    body: 'Beğendiklerin ve izlediklerinden çıkan zevk profilin, puanların ve yorumların bir hesapla oluşur.',
    points: ['Film DNA', 'Yorumlarım', 'Hesap ayarları'],
  },
]

const fallback: GateCopy = {
  icon: Lock,
  eyebrow: 'Üyelere özel',
  title: 'Bu bölüm',
  accent: 'bir hesapla açılır.',
  body: 'Göz atmaya hesapsız devam edebilirsin; kaydetmek ve kişiselleştirmek için ücretsiz bir hesap yeterli.',
  points: [],
}

/**
 * A members-only page seen by a guest: the page's place in the app stays (sidebar, address), and it explains what the
 * area does with one primary action. Browsing without an account remains one click away.
 */
export function MemberGate() {
  const location = useLocation()
  const here = location.pathname + location.search
  const { icon: Icon, eyebrow, title, accent, body, points } = gates.find((g) => g.match(location.pathname)) ?? fallback

  return (
    <section className="px-(--gutter) pt-10 pb-24 sm:pt-16" data-testid="member-gate">
      <div className="max-w-2xl animate-rise-in">
        <span aria-hidden className="grid size-12 place-items-center rounded-full border border-line-strong bg-surface text-fg-muted">
          <Icon className="size-5" strokeWidth={1.75} />
        </span>
        <p className="mt-7 text-eyebrow font-medium text-fg-muted uppercase">{eyebrow}</p>
        <h1 className="mt-4 font-display text-display font-semibold text-fg">
          {title} <em className="font-medium text-emphasis">{accent}</em>
        </h1>
        <p className="mt-5 max-w-xl text-[16.5px] leading-relaxed text-fg-muted">{body}</p>
        {points.length > 0 && (
          <ul className="mt-6 flex flex-wrap gap-2">
            {points.map((point) => (
              <li key={point} className="rounded-full border border-line px-3.5 py-1.5 text-[13px] text-fg-muted">{point}</li>
            ))}
          </ul>
        )}
        <div className="mt-9 flex flex-col gap-2.5 sm:flex-row sm:items-center">
          <Link to={`${routes.register}?returnTo=${encodeURIComponent(here)}`} className={buttonVariants({ variant: 'primary' })}>
            Ücretsiz hesap oluştur
          </Link>
          <Link to={loginPathFor(here)} className={buttonVariants({ variant: 'secondary', className: 'border-line-strong bg-surface text-fg' })}>
            Giriş yap
          </Link>
          <Link to={routes.discover} className={buttonVariants({ variant: 'ghost' })}>Hesapsız göz at</Link>
        </div>
      </div>
    </section>
  )
}
