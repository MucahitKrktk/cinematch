import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/api.dart';
import '../../data/models.dart';
import '../../core/theme/app_icons.dart';

/// A featured backdrop for the auth screens: this week's trending titles with artwork, in a random order.
/// Trends are public, so it fills the screen before anyone signs in (the onboarding catalogue needs an account).
class AuthBackdrop extends StatefulWidget {
  const AuthBackdrop({super.key, this.index = 0});
  final int index;

  static List<MediaSummary>? _cache;
  static Future<List<MediaSummary>>? _loading;

  /// Loaded once per app run and shared by every auth screen; an empty list when nothing could be fetched.
  static Future<List<MediaSummary>> load(CineMatchApi api) {
    if (_cache case final cached?) return Future.value(cached);
    return _loading ??= () async {
      List<MediaSummary> items;
      try {
        items = [for (final t in (await api.trends(TrendWindow.week, null)).items) t.media];
      } on Object {
        items = const [];
      }
      if (items.where((m) => m.backdropUrl != null).isEmpty) {
        try {
          items = await api.onboardingCatalog();
        } on Object {
          items = const [];
        }
      }
      final withArt = items.where((m) => m.backdropUrl != null).toList()..shuffle();
      if (withArt.isNotEmpty) _cache = withArt;
      _loading = null;
      return withArt;
    }();
  }

  /// The title on screen for [index], or null while loading.
  static MediaSummary? current(int index) {
    final items = _cache;
    return items == null || items.isEmpty ? null : items[index % items.length];
  }

  @override
  State<AuthBackdrop> createState() => _AuthBackdropState();
}

class _AuthBackdropState extends State<AuthBackdrop> {
  @override
  void initState() {
    super.initState();
    if (AuthBackdrop._cache == null) {
      AuthBackdrop.load(AppScope.read(context).api).then((_) {
        if (mounted) setState(() {});
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final m = AuthBackdrop.current(widget.index);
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
              child: OverStill(
                child: SizedBox(
                  height: top + 168,
                  child: Stack(
                    fit: StackFit.expand,
                    children: [
                      // The still dissolves into the page, in either theme, instead of ending in a dark band.
                      ShaderMask(
                        blendMode: BlendMode.dstIn,
                        shaderCallback: (rect) => const LinearGradient(
                          begin: Alignment.topCenter,
                          end: Alignment.bottomCenter,
                          stops: [0, 0.45, 1],
                          colors: [Color(0xFFFFFFFF), Color(0xFFFFFFFF), Color(0x00FFFFFF)],
                        ).createShader(rect),
                        child: Stack(
                          fit: StackFit.expand,
                          children: [
                            AuthBackdrop(index: backdropIndex),
                            const Scrim(from: Alignment.topCenter, to: Alignment.bottomCenter, stops: [0, 0.4, 0.9], strength: 0.7),
                          ],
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
