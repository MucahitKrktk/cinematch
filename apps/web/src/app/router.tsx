import { createBrowserRouter, Navigate, type RouteObject } from 'react-router'
import { SettingsPage } from '@/features/account/SettingsPage'
import { ForgotPasswordPage } from '@/features/auth/ui/ForgotPasswordPage'
import { LoginPage } from '@/features/auth/ui/LoginPage'
import { ResetPasswordPage } from '@/features/auth/ui/ResetPasswordPage'
import { RegisterPage } from '@/features/auth/ui/RegisterPage'
import { HomePage } from '@/features/home/HomePage'
import { DiscoverPage } from '@/features/discover/DiscoverPage'
import { PrivacyPage } from '@/features/legal/PrivacyPage'
import { TermsPage } from '@/features/legal/TermsPage'
import { LibraryPage } from '@/features/library/LibraryPage'
import { ListDetailPage } from '@/features/lists/ListDetailPage'
import { ListsPage } from '@/features/lists/ListsPage'
import { SharedListPage } from '@/features/lists/SharedListPage'
import { MediaDetailPage } from '@/features/media-detail/MediaDetailPage'
import { ModerationPage } from '@/features/moderation/ModerationPage'
import { NotificationsPage } from '@/features/notifications/NotificationsPage'
import { OnboardingPage } from '@/features/onboarding/OnboardingPage'
import { PersonPage } from '@/features/person/PersonPage'
import { ProfilePage } from '@/features/profile/ProfilePage'
import { TasteTitlesPage } from '@/features/profile/TasteTitlesPage'
import { SearchPage } from '@/features/search/SearchPage'
import { FollowingPage } from '@/features/social/FollowingPage'
import { UserProfilePage } from '@/features/social/UserProfilePage'
import { SwipePage } from '@/features/swipe/SwipePage'
import { TonightPage } from '@/features/tonight/TonightPage'
import { TrendsPage } from '@/features/trends/TrendsPage'
import { routes } from '@/shared/config/routes'
import { AppShell } from './layout/AppShell'
import { GuestOnly, OnboardingGate, RequireAuth, RequireOnboarded, SessionBoundary } from './routes/guards'
import { NotFoundPage } from './routes/NotFoundPage'
import { RouteErrorBoundary } from './routes/RouteErrorBoundary'
import type { RouteHandle } from './routes/routeHandle'

const titled = (title: string) => ({ title }) satisfies RouteHandle

export const router = createBrowserRouter([
  {
    element: <SessionBoundary />,
    errorElement: <RouteErrorBoundary />,
    children: [
      {
        element: <GuestOnly />,
        children: [
          { path: routes.login, element: <LoginPage />, handle: titled('Giriş yap') },
          { path: routes.register, element: <RegisterPage />, handle: titled('Kayıt ol') },
        ],
      },
      {
        // Not guest-only: a signed-in member can open a reset link too.
        children: [
          { path: routes.forgotPassword, element: <ForgotPasswordPage />, handle: titled('Şifremi unuttum') },
          { path: routes.resetPassword, element: <ResetPasswordPage />, handle: titled('Yeni şifre') },
        ],
      },
      {
        element: <OnboardingGate />,
        children: [{ path: routes.onboarding, element: <OnboardingPage />, handle: titled('Zevkini tanıyalım') }],
      },
      {
        element: <RequireOnboarded />,
        children: [
          {
            element: <AppShell />,
            children: [
              { index: true, element: <HomePage />, handle: { title: 'Ana Sayfa', onArtwork: true } satisfies RouteHandle },
              ...[routes.filmPattern, routes.seriesPattern, routes.moviePattern].map(
                (path): RouteObject => ({
                  path,
                  element: <MediaDetailPage />,
                  handle: { title: 'Film Detayı', managesDocumentMeta: true, onArtwork: true } satisfies RouteHandle,
                }),
              ),
              { path: routes.discover, element: <DiscoverPage />, handle: { title: 'Keşfet' } satisfies RouteHandle },
              { path: routes.sharedListPattern, element: <SharedListPage />, handle: { title: 'Paylaşılan liste' } satisfies RouteHandle },
              { path: routes.personPattern, element: <PersonPage />, handle: { title: 'Kişi' } satisfies RouteHandle },
              { path: routes.search, element: <SearchPage />, handle: { title: 'Arama' } satisfies RouteHandle },
              { path: routes.tonight, element: <TonightPage />, handle: { title: 'Bu Akşam Ne İzlesem?', onArtwork: true, alwaysDark: true } satisfies RouteHandle },
              { path: routes.trends, element: <TrendsPage />, handle: { title: 'Trendler' } satisfies RouteHandle },
              { path: routes.privacy, element: <PrivacyPage />, handle: { title: 'Gizlilik Politikası' } satisfies RouteHandle },
              { path: routes.terms, element: <TermsPage />, handle: { title: 'Kullanım Koşulları' } satisfies RouteHandle },
              {
                element: <RequireAuth />,
                children: [
                  {
                    path: routes.swipe,
                    element: <SwipePage />,
                    handle: { title: 'Kaydır', hideFooter: true, onArtwork: true, alwaysDark: true } satisfies RouteHandle,
                  },
                  { path: '/library', element: <Navigate to={routes.watchlist} replace /> },
                  // Old addresses: favourites and likes are the hearts of the library now.
                  { path: '/library/favorites', element: <Navigate to={routes.loved} replace /> },
                  { path: '/library/liked', element: <Navigate to={routes.loved} replace /> },
                  { path: routes.taste, element: <TasteTitlesPage />, handle: { title: 'Zevkini oluşturanlar' } satisfies RouteHandle },
                  { path: '/library/:view', element: <LibraryPage />, handle: { title: 'Filmlerim' } satisfies RouteHandle },
                  { path: routes.settings, element: <SettingsPage />, handle: { title: 'Ayarlar' } satisfies RouteHandle },
                  { path: routes.profile, element: <ProfilePage />, handle: { title: 'Profil' } satisfies RouteHandle },
                  { path: routes.lists, element: <ListsPage />, handle: { title: 'Listelerin' } satisfies RouteHandle },
                  { path: routes.listPattern, element: <ListDetailPage />, handle: { title: 'Liste' } satisfies RouteHandle },
                  { path: routes.notifications, element: <NotificationsPage />, handle: { title: 'Bildirimler' } satisfies RouteHandle },
                  { path: routes.moderation, element: <ModerationPage />, handle: { title: 'Moderasyon' } satisfies RouteHandle },
                  { path: routes.following, element: <FollowingPage />, handle: { title: 'Takip Ettiklerim' } satisfies RouteHandle },
                  { path: routes.userPattern, element: <UserProfilePage />, handle: { title: 'Üye profili' } satisfies RouteHandle },
                ],
              },
              { path: '*', element: <NotFoundPage />, handle: titled('Sayfa bulunamadı') },
            ],
          },
        ],
      },
    ],
  },
])
