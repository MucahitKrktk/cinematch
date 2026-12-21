import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import '../profile/taste_widgets.dart';
import 'follow_button.dart';
import 'safety.dart';
import '../../core/theme/app_icons.dart';

/// Public member profile: name, counts, one follow action and a minimal third-person taste summary.
class MemberScreen extends StatelessWidget {
  const MemberScreen({super.key, required this.id});
  final String id;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return CmPage(
      title: 'Üye profili',
      slivers: [
        SliverToBoxAdapter(
          child: Loader<PublicProfile>(
            reloadKey: (id, app.revision),
            load: () => app.api.publicProfile(id),
            errorTitle: 'Profil açılamadı',
            builder: (context, p, _) {
              final c = context.cm;
              final t = p.taste;
              if (p.isBlocked) {
                return EmptyState(
                  title: p.displayName,
                  body: 'Bu üyeyi engelledin. Birbirinizin yorumlarını ve listelerini göremezsiniz.',
                  icon: AppIcons.noPerson,
                  action: UnblockButton(id: p.id, name: p.displayName),
                );
              }
              return Gutter(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Avatar(p.displayName, size: 84),
                    const SizedBox(height: 18),
                    const Eyebrow('CineMatch üyesi'),
                    const SizedBox(height: 8),
                    Semantics(
                      header: true,
                      child: DisplayHeading(
                        p.displayName,
                        style: CmType.display(36, color: c.fg, weight: FontWeight.w600),
                      ),
                    ),
                    const SizedBox(height: 6),
                    Text.rich(
                      TextSpan(
                        children: [
                          TextSpan(
                            text: '${p.followerCount}',
                            style: CmType.display(20, color: c.fg, weight: FontWeight.w600),
                          ),
                          TextSpan(text: ' takipçi · ', style: CmType.body(c.fgMuted, size: 14)),
                          TextSpan(
                            text: '${p.followingCount}',
                            style: CmType.display(20, color: c.fg, weight: FontWeight.w600),
                          ),
                          TextSpan(text: ' takip ettiği', style: CmType.body(c.fgMuted, size: 14)),
                        ],
                      ),
                    ),
                    const SizedBox(height: 18),
                    if (p.isSelf)
                      CmButton(label: 'Film DNA’nı gör', icon: AppIcons.taste, expand: true, onPressed: () => context.go('/profile'))
                    else ...[
                      FollowButton(userId: p.id, name: p.displayName, following: p.isFollowing),
                      const SizedBox(height: 6),
                      Row(
                        children: [
                          Expanded(
                            child: CmButton(
                              label: 'Bildir',
                              icon: AppIcons.flag,
                              variant: ButtonVariant.ghost,
                              size: ButtonSize.sm,
                              onPressed: () => reportMember(context, p.id),
                            ),
                          ),
                          Expanded(
                            child: CmButton(
                              label: 'Engelle',
                              icon: AppIcons.noPerson,
                              variant: ButtonVariant.ghost,
                              size: ButtonSize.sm,
                              onPressed: () => blockMember(context, p.id, p.displayName),
                            ),
                          ),
                        ],
                      ),
                    ],
                    const SizedBox(height: 40),
                    Text('Zevk özeti', style: CmType.section(c.fg)),
                    const SizedBox(height: 14),
                    if (t == null)
                      EmptyState(
                        margin: EdgeInsets.zero,
                        title: 'Zevki henüz şekilleniyor',
                        body: '${p.displayName.split(' ').first} birkaç yapım daha değerlendirdiğinde burada bir özet belirecek.',
                      )
                    else ...[
                      EditorialHeader(
                        title: t.stage == TasteStage.strong ? 'Belirgin bir' : 'Zevki',
                        accent: t.stage == TasteStage.strong ? 'zevki var' : 'şekilleniyor',
                        size: 30,
                      ),
                      const SizedBox(height: 10),
                      Text(tasteSummary(t, thirdPerson: true), style: CmType.display(20, color: c.fg, italic: true).copyWith(height: 1.35)),
                      const SizedBox(height: 18),
                      for (final g in t.topGenres)
                        ShareBar(
                          label: g.name,
                          value: g.share,
                          onTap: () => context.go(Uri(path: '/discover', queryParameters: {'genre': g.name}).toString()),
                        ),
                      const SizedBox(height: 16),
                      Wrap(
                        spacing: 8,
                        runSpacing: 8,
                        children: [
                          if (t.movieShare != null)
                            PillChip(
                              label: t.movieShare! >= 0.5 ? 'Daha çok film izliyor' : 'Daha çok dizi izliyor',
                              icon: t.movieShare! >= 0.5 ? AppIcons.film : AppIcons.series,
                            ),
                          if (t.favoriteEra != null) PillChip(label: 'Favori dönem: ${t.favoriteEra}', icon: AppIcons.calendar),
                        ],
                      ),
                    ],
                    const SizedBox(height: Space.section),
                  ],
                ),
              );
            },
          ),
        ),
      ],
    );
  }
}
