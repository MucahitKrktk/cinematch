import 'dart:ui';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/util/format.dart';
import '../../core/util/text_size.dart';
import '../../core/widgets/artwork.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/api.dart';
import '../../data/models.dart';
import '../../core/theme/app_icons.dart';
import '../../core/widgets/glass.dart';

final _moodIcons = {
  Mood.calm: AppIcons.calm,
  Mood.thrilling: AppIcons.thrilling,
  Mood.thoughtful: AppIcons.thoughtful,
  Mood.fun: AppIcons.fun,
  Mood.romantic: AppIcons.like,
  Mood.dark: AppIcons.dark,
};

enum _Step { mood, type, time }

/// Full-screen decision flow. Each choice is a step the back gesture walks through; once all three are made the
/// stage shows one decision, with alternatives below and the choices editable on top.
class TonightScreen extends StatefulWidget {
  const TonightScreen({super.key, this.initialMood});
  final Mood? initialMood;

  @override
  State<TonightScreen> createState() => _TonightScreenState();
}

class _TonightScreenState extends State<TonightScreen> {
  late TonightChoices _choices = TonightChoices(mood: widget.initialMood);
  final List<String> _shown = [];
  int _round = 0;
  TonightDecision? _decision;
  Object? _error;
  bool _loading = false;
  String? _backdrop;

  _Step? get _step => _choices.mood == null
      ? _Step.mood
      : _choices.type == null
      ? _Step.type
      : _choices.time == null
      ? _Step.time
      : null;

  @override
  void initState() {
    super.initState();
    AppScope.read(context).api.homeFeed().then((f) {
      if (mounted && f.featured.isNotEmpty) setState(() => _backdrop = f.featured.first.media.backdropSmallUrl);
    }, onError: (_) {});
  }

  void _answer(TonightChoices next) {
    setState(() => _choices = next);
    if (next.isComplete) _decide(reset: true);
  }

  Future<void> _decide({bool reset = false}) async {
    if (reset) {
      _shown.clear();
      _round = 0;
    }
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final d = await AppScope.read(context).api.tonight(_choices, _shown, _round);
      if (!mounted) return;
      setState(() {
        _decision = d;
        _loading = false;
        if (d.pick != null) _shown.addAll([d.pick!.media.id, ...d.alternatives.map((a) => a.media.id)]);
      });
    } catch (e) {
      if (mounted) {
        setState(() {
          _error = e;
          _loading = false;
        });
      }
    }
  }

  void _reroll() {
    _round++;
    _decide();
  }

  /// Re-opens one step while keeping the other answers, so answering it returns straight to a decision.
  void _reopen(_Step step) => setState(() {
    _decision = null;
    _choices = switch (step) {
      _Step.mood => _choices.copyWith(mood: () => null),
      _Step.type => _choices.copyWith(type: () => null, time: () => null),
      _Step.time => _choices.copyWith(time: () => null),
    };
  });

  void _back() {
    if (_step == null || (_step == _Step.mood && _choices.type == null)) {
      context.pop();
      return;
    }
    setState(() {
      _decision = null;
      _choices = switch (_step) {
        _Step.time => _choices.copyWith(type: () => null),
        _Step.type => _choices.copyWith(mood: () => null),
        _ => _choices,
      };
    });
  }

  @override
  Widget build(BuildContext context) {
    final step = _step;
    return PopScope(
      canPop: step == _Step.mood && _choices.type == null,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) step == null ? context.pop() : _back();
      },
      child: OverStill(
        child: Scaffold(
          backgroundColor: Cm.mediaScrim,
          body: AnimatedSwitcher(
            duration: Motion.of(context, Motion.page),
            switchInCurve: Motion.emphasized,
            child: step != null
                ? _ChoiceStep(
                    key: ValueKey(step),
                    step: step,
                    choices: _choices,
                    backdrop: _backdrop,
                    onAnswer: _answer,
                    onClose: () => context.pop(),
                    onBack: step == _Step.mood ? null : _back,
                  )
                : _loading && _decision == null
                ? const Center(
                    child: SizedBox.square(
                      dimension: 22,
                      child: CircularProgressIndicator.adaptive(strokeWidth: 2, valueColor: AlwaysStoppedAnimation(Cm.mediaFg)),
                    ),
                  )
                : _error != null
                ? Theme(
                    data: Theme.of(context),
                    child: ErrorState(error: _error!, onRetry: _decide),
                  )
                : _DecisionView(
                    key: ValueKey(_decision!.pick?.media.id ?? 'none'),
                    decision: _decision!,
                    choices: _choices,
                    loading: _loading,
                    onReroll: _reroll,
                    onReopen: _reopen,
                    onClose: () => context.pop(),
                  ),
          ),
        ),
      ),
    );
  }
}

// ---- choice steps ------------------------------------------------------------------------------------------------

class _Option {
  const _Option(this.label, this.icon, this.apply, {this.hint});
  final String label;
  final String? hint;
  final IconData icon;
  final TonightChoices Function(TonightChoices) apply;
}

class _ChoiceStep extends StatelessWidget {
  const _ChoiceStep({
    super.key,
    required this.step,
    required this.choices,
    required this.backdrop,
    required this.onAnswer,
    required this.onClose,
    this.onBack,
  });
  final _Step step;
  final TonightChoices choices;
  final String? backdrop;
  final ValueChanged<TonightChoices> onAnswer;
  final VoidCallback onClose;
  final VoidCallback? onBack;

  @override
  Widget build(BuildContext context) {
    final top = MediaQuery.paddingOf(context).top;
    final bottom = MediaQuery.paddingOf(context).bottom;
    final series = choices.type == TonightType.tv;
    final (String q, String accent, List<_Option> options) = switch (step) {
      _Step.mood => (
        'Bu akşam nasıl bir',
        'ruh halindesin?',
        [for (final m in Mood.values) _Option(m.label, _moodIcons[m]!, (c) => c.copyWith(mood: () => m))],
      ),
      _Step.type => (
        'Film mi,',
        'dizi mi?',
        [
          _Option('Film', AppIcons.film, (c) => c.copyWith(type: () => TonightType.movie)),
          _Option('Dizi', AppIcons.series, (c) => c.copyWith(type: () => TonightType.tv)),
          _Option('Fark etmez', AppIcons.shuffle, (c) => c.copyWith(type: () => TonightType.any)),
        ],
      ),
      _Step.time => (
        'Ne kadar',
        'vaktin var?',
        [
          _Option(
            series ? 'Kısa bölümler' : '90 dk veya daha kısa',
            AppIcons.hourglass,
            (c) => c.copyWith(time: () => TonightTime.short),
            hint: series ? '30 dakikaya kadar' : null,
          ),
          _Option(
            series ? 'Bir saate kadar bölümler' : '2 saate kadar',
            AppIcons.clock,
            (c) => c.copyWith(time: () => TonightTime.medium),
            hint: series ? '60 dakikaya kadar' : null,
          ),
          _Option(
            series ? 'Bölüm süresi önemli değil' : 'Süre önemli değil',
            AppIcons.anyLength,
            (c) => c.copyWith(time: () => TonightTime.any),
          ),
        ],
      ),
    };
    final index = step.index;
    return StageScroll(
      background: Stack(
        fit: StackFit.expand,
        children: [
          Opacity(
            opacity: 0.55,
            child: ImageFiltered(
              imageFilter: ImageFilter.blur(sigmaX: 24, sigmaY: 24, tileMode: TileMode.decal),
              child: Artwork(backdrop, cacheWidth: 400),
            ),
          ),
          const Scrim(stops: [0, 0.6, 1], strength: 1),
          ColoredBox(color: Cm.mediaScrim.withValues(alpha: 0.35)),
        ],
      ),
      top: Padding(
        padding: EdgeInsets.fromLTRB(8, top + 4, 8, 16),
        child: Builder(
          builder: (context) {
            final progress = Semantics(
              label: 'Soru ${index + 1} / 3',
              excludeSemantics: true,
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Text('${index + 1} / 3', style: CmType.number(Cm.mediaMuted, size: 13, weight: FontWeight.w500)),
                  const SizedBox(width: 10),
                  for (var i = 0; i < 3; i++)
                    Container(
                      width: 22,
                      height: 3,
                      margin: const EdgeInsets.symmetric(horizontal: 2),
                      decoration: BoxDecoration(
                        color: i <= index ? Cm.white : Cm.mediaFg.withValues(alpha: 0.25),
                        borderRadius: BorderRadius.circular(2),
                      ),
                    ),
                ],
              ),
            );
            final controls = Row(
              children: [
                GlassIconButton(
                  icon: onBack == null ? AppIcons.close : AppIcons.back,
                  label: onBack == null ? 'Kapat' : 'Önceki soru',
                  onTap: onBack ?? onClose,
                ),
                const Spacer(),
                // At accessibility text sizes the step counter takes its own line instead of crowding the buttons.
                if (!isAccessibilityText(context)) progress,
                // Later steps: "back" leads, and the modal can still be dismissed from the trailing corner.
                if (onBack != null) ...[
                  const SizedBox(width: 8),
                  GlassIconButton(icon: AppIcons.close, label: 'Kapat', onTap: onClose),
                ] else
                  const SizedBox(width: 12),
              ],
            );
            if (!isAccessibilityText(context)) return controls;
            return Column(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                controls,
                Padding(padding: const EdgeInsets.only(top: 6, right: 12), child: progress),
              ],
            );
          },
        ),
      ),
      // Content sits low on the screen, in thumb reach.
      bottom: Padding(
        padding: EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, bottom + 20),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Eyebrow('Bu akşam ne izlesem?', onArtwork: true),
            const SizedBox(height: 12),
            EditorialHeader(title: q, accent: accent, accentOnNewLine: true, size: 40, onArtwork: true),
            const SizedBox(height: 24),
            if (step == _Step.mood)
              TwoColumnWrap(
                children: [for (final o in options) _OptionTile(option: o, onTap: () => onAnswer(o.apply(choices)))],
              )
            else
              for (final o in options)
                Padding(
                  padding: const EdgeInsets.only(bottom: 10),
                  child: _OptionTile(option: o, onTap: () => onAnswer(o.apply(choices))),
                ),
          ],
        ),
      ),
    );
  }
}

class _OptionTile extends StatelessWidget {
  const _OptionTile({required this.option, required this.onTap});
  final _Option option;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Pressable(
    onTap: onTap,
    semanticLabel: [option.label, ?option.hint].join(', '),
    excludeChildSemantics: true,
    haptic: true,
    borderRadius: BorderRadius.circular(16),
    child: ClipRRect(
      borderRadius: BorderRadius.circular(16),
      child: Frosted(
        filter: ImageFilter.blur(sigmaX: 14, sigmaY: 14),
        child: Container(
          constraints: const BoxConstraints(minHeight: 60),
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
          decoration: BoxDecoration(
            color: Cm.mediaFg.withValues(alpha: 0.07),
            borderRadius: BorderRadius.circular(16),
            border: Border.all(color: Cm.mediaFg.withValues(alpha: 0.14)),
          ),
          child: Row(
            children: [
              Container(
                width: 36,
                height: 36,
                decoration: BoxDecoration(shape: BoxShape.circle, color: Cm.white.withValues(alpha: 0.12)),
                child: Icon(option.icon, size: 18, color: Cm.white),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    Text(option.label, style: CmType.label(Cm.mediaFg, size: 15, weight: FontWeight.w600), maxLines: 2),
                    if (option.hint != null) Text(option.hint!, style: CmType.meta(Cm.mediaMuted, size: 12.5)),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    ),
  );
}

// ---- decision ----------------------------------------------------------------------------------------------------

class _DecisionView extends StatelessWidget {
  const _DecisionView({
    super.key,
    required this.decision,
    required this.choices,
    required this.loading,
    required this.onReroll,
    required this.onReopen,
    required this.onClose,
  });
  final TonightDecision decision;
  final TonightChoices choices;
  final bool loading;
  final VoidCallback onReroll;
  final ValueChanged<_Step> onReopen;
  final VoidCallback onClose;

  @override
  Widget build(BuildContext context) {
    final pick = decision.pick;
    final size = MediaQuery.sizeOf(context);
    final top = MediaQuery.paddingOf(context).top;
    final bottom = MediaQuery.paddingOf(context).bottom;
    final timeLabel = switch ((choices.type, choices.time)) {
      (TonightType.tv, TonightTime.short) => 'Kısa bölümler',
      (TonightType.tv, TonightTime.medium) => '≤ 60 dk bölüm',
      (_, TonightTime.short) => '≤ 90 dk',
      (_, TonightTime.medium) => '≤ 2 saat',
      _ => 'Süre fark etmez',
    };
    final chips = Wrap(
      spacing: 8,
      runSpacing: 8,
      children: [
        PillChip(
          label: choices.mood!.label,
          onArtwork: true,
          onTap: () => onReopen(_Step.mood),
          trailing: Icon(AppIcons.edit, size: 12, color: Cm.mediaMuted),
        ),
        PillChip(
          label: choices.type!.label,
          onArtwork: true,
          onTap: () => onReopen(_Step.type),
          trailing: Icon(AppIcons.edit, size: 12, color: Cm.mediaMuted),
        ),
        PillChip(
          label: timeLabel,
          onArtwork: true,
          onTap: () => onReopen(_Step.time),
          trailing: Icon(AppIcons.edit, size: 12, color: Cm.mediaMuted),
        ),
      ],
    );
    if (pick == null) {
      return Theme(
        data: Theme.of(context),
        child: Padding(
          padding: EdgeInsets.fromLTRB(Space.gutter, top + 60, Space.gutter, bottom + 24),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              chips,
              const Spacer(),
              EditorialHeader(
                title: decision.status == TonightStatus.exhausted ? 'Bu seçimlerle' : 'Şimdilik uygun',
                accent: decision.status == TonightStatus.exhausted ? 'önerecek başka yapım kalmadı.' : 'bir yapım bulamadık.',
                accentOnNewLine: true,
                size: 28,
                onArtwork: true,
                lead: 'Ruh halini ya da süreyi değiştirip yeniden deneyebilirsin.',
              ),
              const SizedBox(height: 22),
              CmButton(label: 'Seçimleri değiştir', variant: ButtonVariant.onArtwork, expand: true, onPressed: () => onReopen(_Step.mood)),
              const SizedBox(height: 10),
              CmButton(label: 'Kapat', variant: ButtonVariant.media, expand: true, onPressed: onClose),
            ],
          ),
        ),
      );
    }
    final m = pick.media;
    final app = AppScope.of(context);
    final inWatchlist = app.stateOf(m.id).inWatchlist;
    return CustomScrollView(
      slivers: [
        SliverToBoxAdapter(
          // The stage is at least the screen tall; with large text it grows instead of letting the copy run under the chips.
          child: Stack(
            children: [
              Positioned.fill(child: Artwork(m.backdropUrl ?? m.posterUrl, alignment: const Alignment(0.1, -0.4))),
              const Positioned.fill(child: Scrim(stops: [0, 0.62, 1], strength: 1)),
              const Positioned.fill(
                child: Scrim(from: Alignment.topCenter, to: Alignment.bottomCenter, stops: [0, 0.2, 0.35], strength: 0.75),
              ),
              IntrinsicHeight(
                child: ConstrainedBox(
                  constraints: BoxConstraints(minHeight: size.height.clamp(640.0, 1000.0)),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      Padding(
                        padding: EdgeInsets.fromLTRB(8, top + 4, Space.gutter, 24),
                        child: Row(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            GlassIconButton(icon: AppIcons.close, label: 'Kapat', onTap: onClose),
                            const SizedBox(width: 8),
                            Expanded(
                              child: Padding(padding: const EdgeInsets.only(top: 2), child: chips),
                            ),
                          ],
                        ),
                      ),
                      const Spacer(),
                      Padding(
                        padding: EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, bottom + 18),
                        child: AnimatedOpacity(
                          opacity: loading ? 0.4 : 1,
                          duration: Motion.of(context, Motion.base),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              const Eyebrow('Bu akşam için seçimimiz', onArtwork: true),
                              const SizedBox(height: 10),
                              Semantics(
                                header: true,
                                child: DisplayHeading(
                                  m.title,
                                  style: CmType.display(34, color: Cm.mediaFg),
                                  maxLines: 2,
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ),
                              const SizedBox(height: 8),
                              Wrap(
                                spacing: 12,
                                runSpacing: 6,
                                crossAxisAlignment: WrapCrossAlignment.center,
                                children: [
                                  Text(formatMeta(m), style: CmType.meta(Cm.mediaMuted, size: 14)),
                                  if (m.rating != null) RatingBadge(m.rating!.value, color: Cm.mediaFg),
                                  if (pick.matchPercent != null) MatchBadge(pick.matchPercent!),
                                ],
                              ),
                              const SizedBox(height: 14),
                              _WhyThis(pick: pick),
                              const SizedBox(height: 18),
                              CmButton(
                                label: 'Bunu İzle',
                                variant: ButtonVariant.onArtwork,
                                icon: AppIcons.play,
                                expand: true,
                                size: ButtonSize.lg,
                                onPressed: () => context.go('/home/m/${m.id}'),
                              ),
                              const SizedBox(height: 10),
                              Row(
                                children: [
                                  Expanded(
                                    child: CmButton(
                                      label: 'Başka bir şey seç',
                                      icon: AppIcons.refresh,
                                      variant: ButtonVariant.media,
                                      busy: loading,
                                      onPressed: decision.canReroll ? onReroll : null,
                                    ),
                                  ),
                                  const SizedBox(width: 8),
                                  RoundToggle(
                                    icon: AppIcons.add,
                                    activeIcon: AppIcons.check,
                                    label: inWatchlist ? 'Listende' : 'Listeme ekle',
                                    on: inWatchlist,
                                    onArtwork: true,
                                    onTap: () async {
                                      try {
                                        await app.interact(
                                          m.id,
                                          inWatchlist ? InteractionAction.watchlistRemove : InteractionAction.watchlistAdd,
                                          source: InteractionSource.tonight,
                                        );
                                      } catch (e) {
                                        if (context.mounted) showError(context, e);
                                      }
                                    },
                                  ),
                                ],
                              ),
                            ],
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ),
            ],
          ),
        ),
        if (decision.alternatives.isNotEmpty)
          SliverToBoxAdapter(
            child: Theme(
              data: Theme.of(context),
              child: Container(
                color: context.cm.canvas,
                padding: EdgeInsets.fromLTRB(Space.gutter, 32, Space.gutter, bottom + 32),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const EditorialHeader(title: 'Ya da', accent: 'bunlardan biri', size: 30),
                    const SizedBox(height: 16),
                    for (final a in decision.alternatives) _AlternativeRow(pick: a),
                  ],
                ),
              ),
            ),
          ),
      ],
    );
  }
}

class _WhyThis extends StatelessWidget {
  const _WhyThis({required this.pick});
  final TonightPick pick;

  @override
  Widget build(BuildContext context) {
    String list(List<String> g) => g.map(trLower).join(' ve ');
    final reasons = [
      if (pick.moodGenres.isNotEmpty) 'Ruh haline uygun: ${list(pick.moodGenres.take(2).toList())}.',
      if (pick.tasteGenres.isNotEmpty) 'Zevkine yakın: ${list(pick.tasteGenres)}.',
      if (pick.similarTitle != null) '${pick.similarTitle} gibi yapımları beğenmiştin.',
      if (pick.fitsTime && formatRuntime(pick.media.runtimeMinutes) != null && pick.media.type == MediaType.movie)
        'Süren yetiyor (${formatRuntime(pick.media.runtimeMinutes)}).',
    ];
    final disclosure = pick.relaxed.contains(Relaxation.mood)
        ? 'Bu ruh haline uyan bir yapım kalmadı; zevkine en yakın olanı seçtik.'
        : pick.relaxed.contains(Relaxation.runtime)
        ? 'Süre sınırına uyan bir yapım bulamadık; en yakın seçeneği gösteriyoruz.'
        : null;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          padding: const EdgeInsets.only(left: 12),
          decoration: const BoxDecoration(
            border: Border(left: BorderSide(color: Cm.white, width: 2)),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text('Neden bu?', style: CmType.label(Cm.mediaFg, size: 13.5, weight: FontWeight.w600)),
              const SizedBox(height: 4),
              Text(
                reasons.isEmpty ? 'Çok sevilen, yüksek puanlı bir yapım.' : reasons.join(' '),
                style: CmType.body(Cm.mediaMuted, size: 14, height: 1.45),
                maxLines: 3,
                overflow: TextOverflow.ellipsis,
              ),
            ],
          ),
        ),
        if (disclosure != null) ...[
          const SizedBox(height: 10),
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Padding(
                padding: const EdgeInsets.only(top: 2),
                child: Icon(AppIcons.info, size: 14, color: Cm.mediaMuted),
              ),
              const SizedBox(width: 6),
              Expanded(child: Text(disclosure, style: CmType.meta(Cm.mediaMuted, size: 12.5))),
            ],
          ),
        ],
      ],
    );
  }
}

class _AlternativeRow extends StatelessWidget {
  const _AlternativeRow({required this.pick});
  final TonightPick pick;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final m = pick.media;
    return Pressable(
      onTap: () => context.go('/home/m/${m.id}'),
      semanticLabel: '${m.title}, ${formatMeta(m)}${pick.matchPercent != null ? ', ${formatMatch(pick.matchPercent!)}' : ''}',
      excludeChildSemantics: true,
      child: Container(
        margin: const EdgeInsets.only(bottom: 10),
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(
          color: c.surface,
          borderRadius: BorderRadius.circular(Radii.card),
          border: Border.all(color: c.line),
        ),
        child: Row(
          children: [
            SizedBox(
              width: 128,
              child: AspectRatio(
                aspectRatio: 16 / 9,
                child: ClipRRect(borderRadius: BorderRadius.circular(7), child: Artwork(m.backdropSmallUrl, cacheWidth: 300)),
              ),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    m.title,
                    style: CmType.label(c.fg, size: 15, weight: FontWeight.w600),
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                  ),
                  const SizedBox(height: 3),
                  Text(formatMeta(m), style: CmType.meta(c.fgMuted)),
                  const SizedBox(height: 6),
                  Row(
                    children: [
                      if (m.rating != null) RatingBadge(m.rating!.value),
                      if (pick.matchPercent != null) ...[
                        const SizedBox(width: 8),
                        MatchBadge(pick.matchPercent!, onPage: true, compact: true),
                      ],
                    ],
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}
