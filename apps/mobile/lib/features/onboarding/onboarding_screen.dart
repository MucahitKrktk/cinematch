import 'dart:ui';

import 'package:flutter/material.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import '../../core/theme/app_icons.dart';
import '../../core/widgets/glass.dart';

const _suggested = 3;

class OnboardingScreen extends StatefulWidget {
  const OnboardingScreen({super.key});

  @override
  State<OnboardingScreen> createState() => _OnboardingScreenState();
}

class _OnboardingScreenState extends State<OnboardingScreen> {
  int _step = 0;
  final List<String> _picked = [];
  final Map<String, OnboardingPreference> _prefs = {};
  bool _saving = false;
  Object? _saveError;

  Future<void> _finish({bool skip = false}) async {
    setState(() {
      _saving = true;
      _saveError = null;
    });
    try {
      final app = AppScope.read(context);
      if (skip) {
        await app.skipOnboarding();
      } else {
        await app.completeOnboarding({for (final id in _picked) id: _prefs[id] ?? OnboardingPreference.like});
      }
    } catch (e) {
      if (mounted) {
        setState(() {
          _saving = false;
          _saveError = e;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.read(context);
    return PopScope(
      canPop: _step == 0,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop && _step == 1 && !_saving) setState(() => _step = 0);
      },
      child: Scaffold(
        body: Loader<List<MediaSummary>>(
          load: app.api.onboardingCatalog,
          builder: (context, catalog, _) {
            final byId = {for (final m in catalog) m.id: m};
            return Stack(
              children: [
                AnimatedSwitcher(
                  duration: Motion.of(context, Motion.page),
                  child: _saving
                      ? const _Finishing()
                      : _step == 0
                      ? _PickStep(
                          key: const ValueKey(0),
                          catalog: catalog,
                          picked: _picked,
                          onToggle: (id) => setState(() => _picked.contains(id) ? _picked.remove(id) : _picked.add(id)),
                        )
                      : _PreferenceStep(
                          key: const ValueKey(1),
                          items: _picked.map((id) => byId[id]).whereType<MediaSummary>().toList(),
                          prefs: _prefs,
                          onChanged: (id, p) => setState(() => _prefs[id] = p),
                        ),
                ),
                if (!_saving)
                  Positioned(
                    top: 0,
                    left: 0,
                    right: 0,
                    child: _Header(
                      step: _step,
                      onSkip: () => _finish(skip: true),
                      onBack: _step == 1 ? () => setState(() => _step = 0) : null,
                    ),
                  ),
                if (!_saving)
                  _ActionBar(
                    step: _step,
                    count: _picked.length,
                    error: _saveError,
                    onNext: _step == 0 ? (_picked.isEmpty ? null : () => setState(() => _step = 1)) : _finish,
                  ),
              ],
            );
          },
        ),
      ),
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.step, required this.onSkip, this.onBack});
  final int step;
  final VoidCallback onSkip;
  final VoidCallback? onBack;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final top = MediaQuery.paddingOf(context).top;
    return ClipRect(
      child: Frosted(
        filter: ImageFilter.blur(sigmaX: 20, sigmaY: 20),
        child: Container(
          padding: EdgeInsets.fromLTRB(Space.gutter, top + 6, 8, 10),
          color: c.canvas.withValues(alpha: frostedAlpha(context, 0.85)),
          child: Row(
            children: [
              if (onBack != null) GlassIconButton(icon: AppIcons.back, label: 'Önceki adım', onArtwork: false, onTap: onBack!),
              Expanded(
                child: onBack != null
                    ? const SizedBox.shrink()
                    : Text(
                        'CineMatch',
                        textScaler: TextScaler.noScaling,
                        style: CmType.display(23, color: c.fg, weight: FontWeight.w600),
                        maxLines: 1,
                        overflow: TextOverflow.fade,
                        softWrap: false,
                      ),
              ),
              Semantics(
                label: 'Adım ${step + 1} / 2',
                excludeSemantics: true,
                child: Row(
                  children: [
                    for (var i = 0; i < 2; i++)
                      AnimatedContainer(
                        duration: Motion.of(context, Motion.slow),
                        width: 26,
                        height: 3,
                        margin: const EdgeInsets.symmetric(horizontal: 2),
                        decoration: BoxDecoration(color: i <= step ? c.fg : c.lineStrong, borderRadius: BorderRadius.circular(2)),
                      ),
                  ],
                ),
              ),
              const SizedBox(width: 6),
              CmButton(label: 'Şimdilik atla', variant: ButtonVariant.ghost, size: ButtonSize.sm, onPressed: onSkip),
            ],
          ),
        ),
      ),
    );
  }
}

class _PickStep extends StatelessWidget {
  const _PickStep({super.key, required this.catalog, required this.picked, required this.onToggle});
  final List<MediaSummary> catalog;
  final List<String> picked;
  final ValueChanged<String> onToggle;

  @override
  Widget build(BuildContext context) {
    final top = MediaQuery.paddingOf(context).top;
    final columns = MediaQuery.sizeOf(context).width >= 600 ? 5 : 3;
    return CustomScrollView(
      slivers: [
        SliverPadding(
          padding: EdgeInsets.fromLTRB(Space.gutter, top + 76, Space.gutter, 22),
          sliver: const SliverToBoxAdapter(
            child: EditorialHeader(
              eyebrow: '1 / 2 · Zevkini tanıyalım',
              title: 'İzlediklerini',
              accent: 'seç.',
              lead: 'Daha önce izlediğin yapımlara dokun. En az $_suggested seçim önerilerini belirgin şekilde iyileştirir.',
            ),
          ),
        ),
        SliverPadding(
          padding: EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, MediaQuery.paddingOf(context).bottom + 120),
          sliver: SliverGrid.builder(
            gridDelegate: SliverGridDelegateWithFixedCrossAxisCount(
              crossAxisCount: columns,
              mainAxisSpacing: 12,
              crossAxisSpacing: 12,
              childAspectRatio: 2 / 3,
            ),
            itemCount: catalog.length,
            itemBuilder: (context, i) {
              final m = catalog[i];
              final on = picked.contains(m.id);
              return Pressable(
                onTap: () => onToggle(m.id),
                semanticLabel: '${m.title}, ${m.year ?? ''}',
                toggled: on,
                excludeChildSemantics: true,
                haptic: true,
                child: AnimatedContainer(
                  duration: Motion.of(context, Motion.fast),
                  decoration: BoxDecoration(
                    borderRadius: BorderRadius.circular(Radii.card),
                    border: Border.all(color: on ? Cm.cream : context.cm.line, width: on ? 2.5 : 1),
                  ),
                  clipBehavior: Clip.antiAlias,
                  child: Stack(
                    fit: StackFit.expand,
                    children: [
                      Artwork(m.posterSmallUrl, cacheWidth: 300),
                      AnimatedOpacity(
                        opacity: on ? 1 : 0,
                        duration: Motion.of(context, Motion.fast),
                        child: ColoredBox(color: Cm.mediaScrim.withValues(alpha: 0.35)),
                      ),
                      Positioned(
                        right: 6,
                        top: 6,
                        child: AnimatedScale(
                          scale: on ? 1 : 0,
                          duration: Motion.of(context, Motion.fast),
                          child: Container(
                            width: 26,
                            height: 26,
                            decoration: const BoxDecoration(shape: BoxShape.circle, color: Cm.cream),
                            child: Icon(AppIcons.check, size: 16, color: Cm.creamFg),
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              );
            },
          ),
        ),
      ],
    );
  }
}

class _PreferenceStep extends StatelessWidget {
  const _PreferenceStep({super.key, required this.items, required this.prefs, required this.onChanged});
  final List<MediaSummary> items;
  final Map<String, OnboardingPreference> prefs;
  final void Function(String id, OnboardingPreference p) onChanged;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final top = MediaQuery.paddingOf(context).top;
    return ListView(
      padding: EdgeInsets.fromLTRB(Space.gutter, top + 76, Space.gutter, MediaQuery.paddingOf(context).bottom + 120),
      children: [
        const EditorialHeader(
          eyebrow: '2 / 2 · Son adım',
          title: 'Bunları',
          accent: 'nasıl buldun?',
          lead: 'Beğendiklerin öne çıkar, beğenmediklerin daha az önerilir. Kalbini çalanları favori yap.',
        ),
        const SizedBox(height: 24),
        for (final m in items)
          Container(
            margin: const EdgeInsets.only(bottom: 12),
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(
              color: c.surface.withValues(alpha: 0.6),
              borderRadius: BorderRadius.circular(Radii.card),
              border: Border.all(color: c.line),
            ),
            child: Row(
              children: [
                SizedBox(
                  width: 52,
                  height: 78,
                  child: ClipRRect(borderRadius: BorderRadius.circular(7), child: Artwork(m.posterSmallUrl, cacheWidth: 120)),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        m.title,
                        style: CmType.label(c.fg, size: 15, weight: FontWeight.w600),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                      const SizedBox(height: 8),
                      Wrap(
                        spacing: 6,
                        runSpacing: 6,
                        children: [
                          for (final (p, label, tint) in [
                            (OnboardingPreference.like, 'Beğendim', Cm.like),
                            (OnboardingPreference.dislike, 'Beğenmedim', Cm.dislike),
                            (OnboardingPreference.favorite, 'Favori', Cm.cream),
                          ])
                            _PrefPill(
                              label: label,
                              tint: tint,
                              on: (prefs[m.id] ?? OnboardingPreference.like) == p,
                              onTap: () => onChanged(m.id, p),
                            ),
                        ],
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
      ],
    );
  }
}

class _PrefPill extends StatelessWidget {
  const _PrefPill({required this.label, required this.tint, required this.on, required this.onTap});
  final String label;
  final Color tint;
  final bool on;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final fg = on ? (c.isDark ? Color.lerp(tint, Colors.white, 0.2)! : Color.lerp(tint, Colors.black, 0.35)!) : c.fgMuted;
    return Pressable(
      onTap: onTap,
      semanticLabel: label,
      selected: on,
      excludeChildSemantics: true,
      borderRadius: BorderRadius.circular(Radii.pill),
      child: AnimatedContainer(
        duration: Motion.of(context, Motion.fast),
        constraints: const BoxConstraints(minHeight: 36),
        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 7),
        decoration: BoxDecoration(
          color: on ? tint.withValues(alpha: 0.16) : Colors.transparent,
          borderRadius: BorderRadius.circular(Radii.pill),
          border: Border.all(color: on ? tint.withValues(alpha: 0.6) : c.lineStrong),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            if (on) ...[Icon(AppIcons.check, size: 13, color: fg), const SizedBox(width: 4)],
            Text(label, style: CmType.label(fg, size: 13)),
          ],
        ),
      ),
    );
  }
}

class _ActionBar extends StatelessWidget {
  const _ActionBar({required this.step, required this.count, required this.onNext, this.error});
  final int step;
  final int count;
  final VoidCallback? onNext;
  final Object? error;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final bottom = MediaQuery.paddingOf(context).bottom;
    final hint = step == 0
        ? (count == 0
              ? 'Henüz yapım seçmedin'
              : count < _suggested
              ? '$count seçildi · ${_suggested - count} tane daha önerilir'
              : '$count seçildi')
        : '$count yapım';
    return Positioned(
      left: 0,
      right: 0,
      bottom: 0,
      child: ClipRect(
        child: Frosted(
          filter: ImageFilter.blur(sigmaX: 20, sigmaY: 20),
          child: Container(
            padding: EdgeInsets.fromLTRB(Space.gutter, 12, Space.gutter, bottom + 12),
            decoration: BoxDecoration(
              color: c.canvas.withValues(alpha: frostedAlpha(context, 0.85)),
              border: Border(top: BorderSide(color: c.line)),
            ),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                if (error != null) ...[
                  Text('Seçimlerin kaydedilemedi. Tekrar dener misin?', style: CmType.meta(const Color(0xFFF08A8D))),
                  const SizedBox(height: 8),
                ],
                Row(
                  children: [
                    Expanded(
                      child: Semantics(liveRegion: true, child: Text(hint, style: CmType.label(c.fgMuted, size: 13.5))),
                    ),
                    CmButton(
                      label: step == 0 ? 'Devam et' : 'Tamamla',
                      icon: step == 0 ? AppIcons.forward : AppIcons.check,
                      onPressed: onNext,
                    ),
                  ],
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _Finishing extends StatelessWidget {
  const _Finishing();

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(Space.gutter * 1.5),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const EditorialHeader(title: 'Film zevkini', accent: 'tanımaya başladık.', accentOnNewLine: true, size: 40),
            const SizedBox(height: 18),
            Semantics(liveRegion: true, child: Text('Önerilerin hazırlanıyor…', style: CmType.body(c.fgMuted))),
          ],
        ),
      ),
    );
  }
}
