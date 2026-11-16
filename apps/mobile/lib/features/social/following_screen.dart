import 'dart:async';

import 'package:flutter/material.dart';

import 'activity_widgets.dart';
import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/util/text_size.dart';
import '../../core/widgets/forms.dart';
import '../../core/widgets/media_cards.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/paging.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/models.dart';
import 'follow_button.dart';
import '../../core/theme/app_icons.dart';

class FollowingScreen extends StatefulWidget {
  const FollowingScreen({super.key});

  @override
  State<FollowingScreen> createState() => _FollowingScreenState();
}

class _FollowingScreenState extends State<FollowingScreen> {
  final _search = TextEditingController();
  Timer? _debounce;
  String _q = '';

  @override
  void dispose() {
    _debounce?.cancel();
    _search.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final c = context.cm;
    final searching = _q.length >= 2;
    return CmPage(
      title: 'Takip ettiklerim',
      slivers: [
        SliverToBoxAdapter(
          child: Gutter(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const EditorialHeader(
                  eyebrow: 'Takip ettiklerim',
                  title: 'Zevkine',
                  accent: 'yakın insanlar',
                  lead: 'Zevkini merak ettiğin üyeleri takip et; ne izlediklerinden ilham al.',
                ),
                const SizedBox(height: 20),
                CmTextField(
                  label: 'Üye ara',
                  controller: _search,
                  hint: 'Ad yaz (en az 2 harf)',
                  prefixIcon: AppIcons.search,
                  textInputAction: TextInputAction.search,
                  onChanged: (v) {
                    _debounce?.cancel();
                    _debounce = Timer(const Duration(milliseconds: 250), () => setState(() => _q = v.trim()));
                  },
                ),
                const SizedBox(height: 22),
              ],
            ),
          ),
        ),
        SliverToBoxAdapter(
          child: searching
              ? PagedSection<UserCard>(
                  reloadKey: _q,
                  fetch: (page) => app.api.searchUsers(_q, page: page),
                  keyOf: (u) => u.id,
                  header: (context, first) =>
                      _MembersTitle(first.totalCount == 0 ? 'Arama sonuçları' : 'Arama sonuçları · ${first.totalCount}'),
                  itemBuilder: (context, u) => _MemberRow(user: u),
                  empty: (context) =>
                      EmptyState(title: 'Bu adla bir üye bulunamadı', body: 'Farklı bir yazımla dene.', icon: AppIcons.noPerson),
                )
              : Loader<FollowingPage>(
                  reloadKey: app.revision,
                  load: app.api.following,
                  builder: (context, page, _) => Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const FeedSection(),
                      Gutter(
                        bottom: 14,
                        child: Text.rich(
                          TextSpan(
                            children: [
                              TextSpan(
                                text: '${page.followingCount}',
                                style: CmType.display(22, color: c.fg, weight: FontWeight.w600),
                              ),
                              TextSpan(text: ' takip ettiğin · ', style: CmType.body(c.fgMuted, size: 14)),
                              TextSpan(
                                text: '${page.followerCount}',
                                style: CmType.display(22, color: c.fg, weight: FontWeight.w600),
                              ),
                              TextSpan(text: ' takipçin', style: CmType.body(c.fgMuted, size: 14)),
                            ],
                          ),
                        ),
                      ),
                      PagedSection<UserCard>(
                        initial: page.users,
                        fetch: (n) async => (await app.api.following(page: n)).users,
                        keyOf: (u) => u.id,
                        header: (context, _) => const _MembersTitle('Takip ettiklerin'),
                        itemBuilder: (context, u) => _MemberRow(user: u),
                        empty: (context) => EmptyState(
                          title: 'Henüz kimseyi takip etmiyorsun',
                          body: 'Yukarıdan bir üye arayıp profilini inceleyebilirsin.',
                          icon: AppIcons.people,
                        ),
                      ),
                    ],
                  ),
                ),
        ),
      ],
    );
  }
}

class _MembersTitle extends StatelessWidget {
  const _MembersTitle(this.title);
  final String title;

  @override
  Widget build(BuildContext context) => Gutter(
    bottom: 6,
    child: Semantics(header: true, child: Text(title, style: CmType.label(context.cm.fgMuted, size: 13))),
  );
}

class _MemberRow extends StatelessWidget {
  const _MemberRow({required this.user});
  final UserCard user;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final u = user;
    return Gutter(
      child: Container(
        padding: const EdgeInsets.symmetric(vertical: 10),
        decoration: BoxDecoration(
          border: Border(bottom: BorderSide(color: c.line)),
        ),
        child: AdaptiveRow(
          content: Pressable(
            onTap: () => openMember(context, u.id),
            semanticLabel: '${u.displayName}, ${u.followerCount} takipçi. Profili aç.',
            excludeChildSemantics: true,
            child: AdaptiveRow(
              leading: Avatar(u.displayName),
              content: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    u.displayName,
                    style: CmType.display(20, color: c.fg, weight: FontWeight.w600),
                    maxLines: isAccessibilityText(context) ? null : 1,
                    overflow: isAccessibilityText(context) ? null : TextOverflow.ellipsis,
                  ),
                  Text('${u.followerCount} takipçi', style: CmType.meta(c.fgMuted, size: 12.5)),
                ],
              ),
            ),
          ),
          trailing: FollowButton(userId: u.id, name: u.displayName, following: u.isFollowing, compact: true),
        ),
      ),
    );
  }
}
