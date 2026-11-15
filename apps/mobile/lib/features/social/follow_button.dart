import 'package:flutter/material.dart';

import '../../app/app_state.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/states.dart';
import '../../core/theme/app_icons.dart';

/// Optimistic follow toggle: outline "Takip et" / muted "Takip ediliyor ✓"; failures roll back with a message.
class FollowButton extends StatefulWidget {
  const FollowButton({super.key, required this.userId, required this.name, required this.following, this.compact = false});
  final String userId;
  final String name;
  final bool following;
  final bool compact;

  @override
  State<FollowButton> createState() => _FollowButtonState();
}

class _FollowButtonState extends State<FollowButton> {
  late bool _on = widget.following;
  bool _busy = false;

  @override
  void didUpdateWidget(covariant FollowButton old) {
    super.didUpdateWidget(old);
    if (!_busy && old.following != widget.following) _on = widget.following;
  }

  Future<void> _toggle() async {
    final next = !_on;
    setState(() {
      _on = next;
      _busy = true;
    });
    try {
      final now = await AppScope.read(context).mutate((api) => api.setFollow(widget.userId, next));
      if (!mounted) return;
      setState(() => _on = now); // the server's answer wins
      showMessage(context, now ? '${widget.name} takip ediliyor.' : '${widget.name} artık takip edilmiyor.');
    } catch (e) {
      if (mounted) {
        setState(() => _on = !next);
        showError(context, e);
      }
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => CmButton(
    label: _on ? 'Takip ediliyor' : 'Takip et',
    icon: _on ? AppIcons.check : AppIcons.follow,
    variant: _on ? ButtonVariant.secondary : (widget.compact ? ButtonVariant.outline : ButtonVariant.primary),
    size: widget.compact ? ButtonSize.sm : ButtonSize.md,
    expand: !widget.compact,
    semanticLabel: _on ? '${widget.name} takip ediliyor. Takibi bırakmak için dokun.' : '${widget.name} adlı üyeyi takip et',
    onPressed: _busy ? null : _toggle,
  );
}
