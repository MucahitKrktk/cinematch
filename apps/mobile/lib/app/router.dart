import '../features/auth/guest.dart';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../data/api.dart';
import '../data/models.dart';
import '../features/auth/auth_screens.dart';
import '../features/auth/welcome_screen.dart';
import '../features/detail/detail_screen.dart';
import '../features/discover/discover_screen.dart';
import '../features/discover/search_screen.dart';
import '../features/home/home_screen.dart';
import '../features/library/library_screen.dart';
import '../features/library/list_detail_screen.dart';
import '../features/onboarding/onboarding_screen.dart';
import '../features/profile/legal_screen.dart';
import '../features/profile/profile_screen.dart';
import '../features/profile/settings_screen.dart';
import '../features/social/following_screen.dart';
import '../features/social/safety.dart';
import '../features/social/member_screen.dart';
import '../features/swipe/swipe_screen.dart';
import '../features/tonight/tonight_screen.dart';
import '../features/trends/trends_screen.dart';
import 'app_state.dart';
import '../features/person/person_screen.dart';
import '../features/social/activity_widgets.dart';
import 'shell.dart';

const _publicPaths = {'/welcome', '/login', '/register', '/forgot-password', '/reset-password', '/privacy', '/terms'};

/// Titles, people and members open inside whichever tab you are in (`/<tab>/m/:id`, `/<tab>/p/:id`, `/<tab>/u/:id`).
List<RouteBase> _shared() => [
  GoRoute(
    path: 'm/:id',
    builder: (_, s) => DetailScreen(id: s.pathParameters['id']!),
  ),
  GoRoute(path: 'notifications', builder: (_, _) => const NotificationsScreen()),
  GoRoute(
    path: 'p/:id',
    builder: (_, s) => PersonScreen(id: s.pathParameters['id']!),
  ),
  GoRoute(
    path: 'u/:id',
    builder: (_, s) => MemberScreen(id: s.pathParameters['id']!),
  ),
];

GoRouter buildRouter(AppState app, {String initialLocation = '/home'}) => GoRouter(
  initialLocation: initialLocation,
  refreshListenable: app,
  redirect: (context, state) {
    final path = state.uri.path;
    final public = _publicPaths.contains(path);
    if (!app.signedIn) {
      if (public) return null;
      if (!app.guest) return '/welcome';
      return _guestRedirect(path);
    }
    if (app.needsOnboarding) return path == '/onboarding' ? null : '/onboarding';
    if (path == '/onboarding' || (public && path != '/privacy' && path != '/terms' && path != '/reset-password')) return '/home';
    return null;
  },
  routes: [
    GoRoute(path: '/', redirect: (_, _) => '/home'),
    GoRoute(path: '/welcome', builder: (_, _) => const WelcomeScreen()),
    GoRoute(path: '/login', builder: (_, _) => const LoginScreen()),
    GoRoute(path: '/register', builder: (_, _) => const RegisterScreen()),
    GoRoute(path: '/forgot-password', builder: (_, _) => const ForgotPasswordScreen()),
    GoRoute(
      path: '/reset-password',
      builder: (_, s) => ResetPasswordScreen(token: resetTokenFrom(s.uri)),
    ),
    GoRoute(
      path: '/privacy',
      builder: (_, _) => const LegalScreen(kind: LegalKind.privacy),
    ),
    GoRoute(
      path: '/terms',
      builder: (_, _) => const LegalScreen(kind: LegalKind.terms),
    ),
    GoRoute(path: '/onboarding', builder: (_, _) => const OnboardingScreen()),
    GoRoute(
      path: '/tonight',
      pageBuilder: (_, s) => MaterialPage(
        fullscreenDialog: true,
        child: TonightScreen(initialMood: Mood.values.where((m) => m.name == s.uri.queryParameters['mood']).firstOrNull),
      ),
    ),
    StatefulShellRoute.indexedStack(
      builder: (_, _, shell) => AppShell(shell: shell),
      branches: [
        StatefulShellBranch(
          routes: [
            GoRoute(
              path: '/home',
              builder: (_, _) => const HomeScreen(),
              routes: [
                GoRoute(path: 'trends', builder: (_, _) => const TrendsScreen()),
                ..._shared(),
              ],
            ),
          ],
        ),
        StatefulShellBranch(
          routes: [
            GoRoute(
              path: '/discover',
              builder: (_, s) => TabRoot(index: 1, child: DiscoverScreen(params: s.uri.queryParameters)),
              routes: [
                GoRoute(path: 'search', builder: (_, _) => const SearchScreen()),
                GoRoute(path: 'trends', builder: (_, _) => const TrendsScreen()),
                ..._shared(),
              ],
            ),
          ],
        ),
        StatefulShellBranch(
          routes: [
            GoRoute(
              path: '/swipe',
              builder: (_, _) => const TabRoot(
                index: 2,
                child: MemberOnly(gate: GuestGateKind.swipe, child: SwipeScreen()),
              ),
              routes: _shared(),
            ),
          ],
        ),
        StatefulShellBranch(
          routes: [
            GoRoute(
              path: '/library',
              builder: (_, s) => TabRoot(
                index: 3,
                child: MemberOnly(
                  gate: GuestGateKind.library,
                  child: LibraryScreen(initialTab: s.uri.queryParameters['view']),
                ),
              ),
              routes: [
                GoRoute(
                  path: 'lists/:id',
                  builder: (_, s) => ListDetailScreen(id: s.pathParameters['id']!),
                ),
                ..._shared(),
              ],
            ),
          ],
        ),
        StatefulShellBranch(
          routes: [
            GoRoute(
              path: '/profile',
              builder: (_, _) => const TabRoot(
                index: 4,
                child: MemberOnly(gate: GuestGateKind.profile, child: ProfileScreen()),
              ),
              routes: [
                GoRoute(path: 'following', builder: (_, _) => const FollowingScreen()),
                GoRoute(path: 'taste', builder: (_, _) => const TasteTitlesScreen()),
                GoRoute(
                  path: 'settings',
                  builder: (_, _) => const SettingsScreen(),
                  routes: [GoRoute(path: 'blocked', builder: (_, _) => const BlockedScreen())],
                ),
                ..._shared(),
              ],
            ),
          ],
        ),
      ],
    ),
  ],
);

/// Library tab keys used in `/library?view=`.
LibraryView? libraryViewFrom(String? key) => LibraryView.values.where((v) => v.name == key).firstOrNull;

/// The one-time token of a password-reset link. The e-mail link carries it in the fragment
/// (`/reset-password#token=…`, so it never reaches server logs); `?token=` is accepted too.
String? resetTokenFrom(Uri uri) {
  final fromQuery = uri.queryParameters['token'];
  if (fromQuery != null && fromQuery.isNotEmpty) return fromQuery;
  if (uri.fragment.isEmpty) return null;
  final fromFragment = Uri.splitQueryString(uri.fragment)['token'];
  return fromFragment == null || fromFragment.isEmpty ? null : fromFragment;
}

/// Where a guest may go. Browsing (Home, Keşfet, search, trends, titles, people, "Bu akşam") is open; a members-only
/// screen below a tab falls back to that tab, whose root explains what the area is for.
String? _guestRedirect(String path) {
  final segments = path.split('/').where((s) => s.isNotEmpty).toList();
  if (segments.isEmpty) return null;
  final tab = '/${segments.first}';
  if (const {'/swipe', '/library', '/profile'}.contains(tab)) return segments.length > 1 ? tab : null;
  // Member profiles and notifications can be reached from inside the open tabs.
  if (segments.length > 1 && const {'u', 'notifications'}.contains(segments[1])) return '/profile';
  return null;
}
