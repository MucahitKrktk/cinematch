import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import '../../core/theme/app_icons.dart';

/// A featured backdrop for the auth screens (the public catalog's most popular title with artwork).
class AuthBackdrop extends StatefulWidget {
  const AuthBackdrop({super.key, this.index = 0});
  final int index;

  @override
  State<AuthBackdrop> createState() => _AuthBackdropState();
}

class _AuthBackdropState extends State<AuthBackdrop> {
  static List<MediaSummary>? _cache;
  List<MediaSummary>? _items = _cache;

  @override
  void initState() {
    super.initState();
    if (_items == null) {
      AppScope.read(context).api.onboardingCatalog().then((v) {
        _cache = v.where((m) => m.backdropUrl != null).toList();
        if (mounted) setState(() => _items = _cache);
      }, onError: (_) {});
    }
  }

  @override
  Widget build(BuildContext context) {
    final items = _items;
    final m = items == null || items.isEmpty ? null : items[widget.index % items.length];
    return AnimatedSwitcher(
      duration: Motion.of(context, Motion.slow),
      child: Artwork(m?.backdropUrl, key: ValueKey(m?.id), alignment: const Alignment(0, -0.3)),
    );
  }
}

/// Editorial auth layout: an artwork band on top (with back), then the form column on the canvas.
class AuthLayout extends StatelessWidget {
  const AuthLayout({
    super.key,
    required this.eyebrow,
    required this.title,
    required this.accent,
    this.lead,
    required this.children,
    this.backdropIndex = 0,
  });

  final String eyebrow;
  final String title;
  final String accent;
  final String? lead;
  final List<Widget> children;
  final int backdropIndex;

  @override
  Widget build(BuildContext context) {
    final top = MediaQuery.paddingOf(context).top;
    final bottom = MediaQuery.paddingOf(context).bottom;
    return Scaffold(
      body: AutofillGroup(
        child: CustomScrollView(
          keyboardDismissBehavior: ScrollViewKeyboardDismissBehavior.onDrag,
          slivers: [
            SliverToBoxAdapter(
              child: SizedBox(
                height: top + 168,
                child: Stack(
                  fit: StackFit.expand,
                  children: [
                    AuthBackdrop(index: backdropIndex),
                    const Scrim(stops: [0, 0.6, 1], strength: 1),
                    Positioned(
                      left: 0,
                      right: 0,
                      bottom: 0,
                      height: 60,
                      child: DecoratedBox(
                        decoration: BoxDecoration(
                          gradient: LinearGradient(
                            begin: Alignment.bottomCenter,
                            end: Alignment.topCenter,
                            colors: [context.cm.canvas, context.cm.canvas.withValues(alpha: 0)],
                          ),
                        ),
                      ),
                    ),
                    Positioned(
                      top: top + 4,
                      left: 8,
                      child: GlassIconButton(
                        icon: AppIcons.back,
                        label: 'Geri',
                        onTap: () => context.canPop() ? context.pop() : context.go('/welcome'),
                      ),
                    ),
                  ],
                ),
              ),
            ),
            SliverPadding(
              padding: EdgeInsets.fromLTRB(Space.gutter + 4, 4, Space.gutter + 4, bottom + 28),
              sliver: SliverList.list(
                children: [
                  EditorialHeader(eyebrow: eyebrow, title: title, accent: accent, lead: lead, size: 40),
                  const SizedBox(height: 28),
                  ...children,
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}
