import 'dart:async';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';

import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/text_blocks.dart';
import 'auth_layout.dart';
import '../../core/theme/app_icons.dart';

class WelcomeScreen extends StatefulWidget {
  const WelcomeScreen({super.key});

  @override
  State<WelcomeScreen> createState() => _WelcomeScreenState();
}

class _WelcomeScreenState extends State<WelcomeScreen> {
  int _index = 0;
  Timer? _timer;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _timer?.cancel();
    if (!Motion.reduced(context)) {
      _timer = Timer.periodic(const Duration(seconds: 7), (_) => setState(() => _index++));
    }
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  /// The sample's privacy note, or why a member landed here (session expired, server unreachable).
  static String? _notice(AppState app) => app.api.isSample
      ? 'Prototip: örnek veriyle çalışır. Hesabın ve yaptıkların yalnızca bu cihazda, uygulama açıkken tutulur.'
      : app.sessionNotice;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final bottom = MediaQuery.paddingOf(context).bottom;
    return Scaffold(
      backgroundColor: Cm.mediaScrim,
      body: StageScroll(
        background: Stack(
          fit: StackFit.expand,
          children: [
            AuthBackdrop(index: _index),
            const Scrim(stops: [0.1, 0.55, 0.85], strength: 1),
            const Scrim(from: Alignment.topCenter, to: Alignment.bottomCenter, stops: [0, 0.12, 0.25], strength: 0.6),
          ],
        ),
        top: Padding(
          padding: EdgeInsets.fromLTRB(Space.gutter + 4, MediaQuery.paddingOf(context).top + 12, Space.gutter + 4, 24),
          child: Semantics(
            header: true,
            child: Text(
              'CineMatch',
              textScaler: TextScaler.noScaling,
              style: CmType.display(28, color: Cm.mediaFg, weight: FontWeight.w600),
            ),
          ),
        ),
        bottom: Padding(
          padding: EdgeInsets.fromLTRB(Space.gutter + 4, 0, Space.gutter + 4, bottom + 20),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const EditorialHeader(
                eyebrow: 'Film ve dizi önerileri',
                title: 'İyi filmler',
                accent: 'doğru insanları bulur.',
                accentOnNewLine: true,
                size: 46,
                onArtwork: true,
                lead: 'Zevkini tanıyan öneriler; bu akşam ne izleyeceğine dakikalar içinde karar ver.',
              ),
              const SizedBox(height: 28),
              CmButton(label: 'Hesap oluştur', expand: true, size: ButtonSize.lg, onPressed: () => context.push('/register')),
              const SizedBox(height: 10),
              CmButton(
                label: 'Giriş yap',
                variant: ButtonVariant.media,
                expand: true,
                size: ButtonSize.lg,
                onPressed: () => context.push('/login'),
              ),
              const SizedBox(height: 6),
              Center(
                child: _Link('Hesapsız göz at', () {
                  app.continueAsGuest();
                  context.go('/home');
                }),
              ),
              const SizedBox(height: 6),
              if (_notice(app) case final notice?) ...[
                Container(
                  padding: const EdgeInsets.all(12),
                  decoration: BoxDecoration(
                    color: Cm.mediaScrim.withValues(alpha: 0.6),
                    borderRadius: BorderRadius.circular(Radii.control),
                    border: Border.all(color: Cm.mediaLine.withValues(alpha: 0.2)),
                  ),
                  child: Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Padding(
                        padding: const EdgeInsets.only(top: 1),
                        child: Icon(AppIcons.info, size: 15, color: Cm.mediaMuted),
                      ),
                      const SizedBox(width: 8),
                      Expanded(child: Text(notice, style: CmType.meta(Cm.mediaMuted, size: 12.5))),
                    ],
                  ),
                ),
                if (app.serverUnreachable) ...[
                  const SizedBox(height: 10),
                  CmButton(
                    label: 'Tekrar dene',
                    icon: AppIcons.refresh,
                    variant: ButtonVariant.media,
                    expand: true,
                    onPressed: app.restoreSession,
                  ),
                ],
              ],
              const SizedBox(height: 8),
              Center(
                child: Wrap(
                  alignment: WrapAlignment.center,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  children: [
                    _Link('Gizlilik', () => context.push('/privacy')),
                    Text('·', style: CmType.meta(Cm.mediaMuted)),
                    _Link('Koşullar', () => context.push('/terms')),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _Link extends StatelessWidget {
  const _Link(this.label, this.onTap);
  final String label;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Pressable(
    onTap: onTap,
    semanticLabel: label,
    excludeChildSemantics: true,
    child: Padding(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 12),
      child: Text(label, style: CmType.label(Cm.mediaMuted, size: 13)),
    ),
  );
}
