import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/app_icons.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/text_blocks.dart';

/// What a guest tried to do, in the words the sign-in sheet uses.
enum SignInReason {
  watchlist('Listen seni bekliyor', 'Yapımları kaydetmek için ücretsiz bir hesap oluştur; listen her cihazında seninle gelir.'),
  taste(
    'Zevkini tanıyalım',
    'Beğenilerin, izlediklerin ve puanların önerilerini kişiselleştirir. Kaydetmek için ücretsiz bir hesap oluştur.',
  ),
  list('Kendi listelerini oluştur', 'Yapımları listelere eklemek ve paylaşmak için bir hesap gerekli.'),
  review('Sen ne düşünüyorsun?', 'Puan vermek, yorum yazmak ve yorumları bildirmek için giriş yapmalısın.'),
  people('Zevkine yakın insanlar', 'Üyelerin profillerini görmek ve onları takip etmek için bir hesap gerekli.');

  const SignInReason(this.title, this.body);
  final String title;
  final String body;
}

/// Asks a guest to sign in, on the screen they are on: what the account is for, both ways in, and a way to keep browsing.
Future<void> showSignInSheet(BuildContext context, [SignInReason reason = SignInReason.taste]) => showCmSheet<void>(
  context,
  title: reason.title,
  subtitle: reason.body,
  builder: (sheet) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      CmButton(
        label: 'Ücretsiz hesap oluştur',
        size: ButtonSize.lg,
        onPressed: () {
          Navigator.of(sheet).pop();
          context.push('/register');
        },
      ),
      const SizedBox(height: 10),
      CmButton(
        label: 'Giriş yap',
        variant: ButtonVariant.secondary,
        size: ButtonSize.lg,
        onPressed: () {
          Navigator.of(sheet).pop();
          context.push('/login');
        },
      ),
      const SizedBox(height: 4),
      CmButton(label: 'Şimdilik göz atmaya devam et', variant: ButtonVariant.ghost, onPressed: () => Navigator.of(sheet).pop()),
    ],
  ),
);

/// True for a member. A guest gets the sign-in sheet instead, and the caller stops.
bool ensureMember(BuildContext context, [SignInReason reason = SignInReason.taste]) {
  if (AppScope.read(context).signedIn) return true;
  showSignInSheet(context, reason);
  return false;
}

/// The members-only tabs as a guest sees them: what the area is for and one clear way in. The tab itself stays, so
/// the app's shape is the same with and without an account.
enum GuestGateKind {
  swipe(
    'Kaydır',
    'Kaydırdıkça',
    'seni tanıyoruz.',
    'Kaydırma her kararını zevk profiline işler; bu yüzden bir hesapla çalışır. Kaydırdıkların kaybolmaz, önerilerin her kartta biraz daha sana benzer.',
    ['Sağa: bana göre', 'Sola: bana göre değil', 'Yukarı: sonra izle'],
  ),
  library(
    'Filmlerim',
    'İzlediklerin ve',
    'izleyeceklerin tek yerde.',
    'Listem izleyeceklerini, Kütüphanem izlediklerini tutar. İkisi de sana özeldir ve bir hesapla saklanır.',
    ['Listem: izleyeceklerin', 'Kütüphanem: izlediklerin', 'Kendi listelerin'],
  ),
  profile(
    'Profil',
    'Film DNA’n',
    'burada şekillenir.',
    'Beğendiklerinden ve izlediklerinden çıkan zevk profilin, yorumların ve takip ettiklerin bir hesapla oluşur.',
    ['Film DNA', 'Yorumlarım', 'Takip ettiklerim'],
  );

  const GuestGateKind(this.eyebrow, this.title, this.accent, this.body, this.points);
  final String eyebrow;
  final String title;
  final String accent;
  final String body;
  final List<String> points;

  IconData get icon => switch (this) {
    GuestGateKind.swipe => AppIcons.taste,
    GuestGateKind.library => AppIcons.watchlist,
    GuestGateKind.profile => AppIcons.people,
  };
}

class GuestGate extends StatelessWidget {
  const GuestGate(this.kind, {super.key});
  final GuestGateKind kind;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Scaffold(
      body: SafeArea(
        bottom: false,
        child: SingleChildScrollView(
          padding: EdgeInsets.fromLTRB(Space.gutter, 36, Space.gutter, bottomClearance(context, 32)),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Container(
                width: 48,
                height: 48,
                decoration: BoxDecoration(
                  shape: BoxShape.circle,
                  color: c.surface,
                  border: Border.all(color: c.lineStrong),
                ),
                child: Icon(kind.icon, size: 22, color: c.fgMuted),
              ),
              const SizedBox(height: 26),
              EditorialHeader(
                eyebrow: kind.eyebrow,
                title: kind.title,
                accent: kind.accent,
                accentOnNewLine: true,
                size: 34,
                lead: kind.body,
              ),
              const SizedBox(height: 20),
              Wrap(
                spacing: 8,
                runSpacing: 8,
                children: [
                  for (final point in kind.points)
                    Container(
                      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 7),
                      decoration: BoxDecoration(
                        borderRadius: BorderRadius.circular(Radii.pill),
                        border: Border.all(color: c.line),
                      ),
                      child: Text(point, style: CmType.meta(c.fgMuted)),
                    ),
                ],
              ),
              const SizedBox(height: 30),
              CmButton(label: 'Ücretsiz hesap oluştur', expand: true, size: ButtonSize.lg, onPressed: () => context.push('/register')),
              const SizedBox(height: 10),
              CmButton(
                label: 'Giriş yap',
                variant: ButtonVariant.secondary,
                expand: true,
                size: ButtonSize.lg,
                onPressed: () => context.push('/login'),
              ),
              const SizedBox(height: 6),
              Center(
                child: CmButton(
                  label: 'Hesapsız göz atmaya devam et',
                  variant: ButtonVariant.ghost,
                  onPressed: () => context.go('/discover'),
                ),
              ),
              if (kind == GuestGateKind.profile) ...[
                const SizedBox(height: 18),
                Center(
                  child: Wrap(
                    crossAxisAlignment: WrapCrossAlignment.center,
                    children: [
                      CmButton(
                        label: 'Gizlilik',
                        variant: ButtonVariant.ghost,
                        size: ButtonSize.sm,
                        onPressed: () => context.push('/privacy'),
                      ),
                      CmButton(
                        label: 'Koşullar',
                        variant: ButtonVariant.ghost,
                        size: ButtonSize.sm,
                        onPressed: () => context.push('/terms'),
                      ),
                    ],
                  ),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

/// A tab root that needs an account: members get [child], a guest gets the gate.
class MemberOnly extends StatelessWidget {
  const MemberOnly({super.key, required this.gate, required this.child});
  final GuestGateKind gate;
  final Widget child;

  @override
  Widget build(BuildContext context) => AppScope.of(context).signedIn ? child : GuestGate(gate);
}
