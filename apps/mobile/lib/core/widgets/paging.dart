import 'package:flutter/material.dart';

import '../../data/models.dart';
import '../theme/typography.dart';
import '../theme/tokens.dart';
import 'buttons.dart';
import 'states.dart';

/// A paged list inside a scroll view: loads the first page, then the next one when the reader nears the end of the
/// scroll view ([autoLoad]) or taps "Daha fazla göster". One request at a time; a reload ([reloadKey]) discards any
/// answer still on its way; records already shown are not added twice (by [keyOf]).
class PagedSection<T> extends StatefulWidget {
  const PagedSection({
    super.key,
    required this.fetch,
    required this.keyOf,
    this.itemBuilder,
    this.itemsBuilder,
    this.initial,
    this.header,
    this.empty,
    this.loading,
    this.reloadKey,
    this.autoLoad = true,
    this.moreLabel = 'Daha fazla göster',
    this.footerPadding = const EdgeInsets.fromLTRB(Space.gutter, 8, Space.gutter, 8),
  });

  final Future<PageOf<T>> Function(int page) fetch;
  final Object Function(T item) keyOf;
  final Widget Function(BuildContext context, T item)? itemBuilder;

  /// Instead of [itemBuilder] when the items are laid out together (e.g. overlapping cards).
  final Widget Function(BuildContext context, List<T> items)? itemsBuilder;

  /// A first page the caller already has (it is not fetched again).
  final PageOf<T>? initial;

  /// Above the items, once the first page is in; [PageOf.totalCount] is the server's total, not the loaded count.
  final Widget Function(BuildContext context, PageOf<T> first)? header;
  final Widget Function(BuildContext context)? empty;
  final Widget? loading;
  final Object? reloadKey;

  /// Load on approach to the end of the enclosing scroll view. Off where the list is not at the end of its page
  /// (e.g. reviews in the middle of the detail page): there only the button loads more.
  final bool autoLoad;
  final String moreLabel;

  /// Around the "Daha fazla" button; inside an already padded section only the vertical part is needed.
  final EdgeInsets footerPadding;

  @override
  State<PagedSection<T>> createState() => _PagedSectionState<T>();
}

class _PagedSectionState<T> extends State<PagedSection<T>> {
  final _items = <T>[];
  final _keys = <Object>{};
  PageOf<T>? _first;
  PageOf<T>? _last;
  bool _loading = false;
  Object? _error;

  /// Bumped on every reload; an answer for an older generation is dropped.
  int _generation = 0;
  ScrollPosition? _position;

  @override
  void initState() {
    super.initState();
    _start();
  }

  @override
  void didUpdateWidget(covariant PagedSection<T> old) {
    super.didUpdateWidget(old);
    if (old.reloadKey != widget.reloadKey || !identical(old.initial, widget.initial)) _start();
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final position = widget.autoLoad ? Scrollable.maybeOf(context)?.position : null;
    if (position != _position) {
      _position?.removeListener(_onScroll);
      _position = position?..addListener(_onScroll);
    }
  }

  @override
  void dispose() {
    _position?.removeListener(_onScroll);
    super.dispose();
  }

  void _start() {
    _generation++;
    _items.clear();
    _keys.clear();
    _first = null;
    _last = null;
    _error = null;
    _loading = false;
    if (widget.initial case final page?) {
      _accept(page);
    } else {
      // Runs from initState/didUpdateWidget, where a build follows anyway.
      _loading = true;
      _fetch(1);
    }
  }

  void _accept(PageOf<T> page) {
    for (final item in page.items) {
      if (_keys.add(widget.keyOf(item))) _items.add(item);
    }
    _first ??= page;
    _last = page;
  }

  bool get _hasMore => _last?.hasMore ?? false;

  void _load(int page) {
    if (_loading) return;
    setState(() {
      _loading = true;
      _error = null;
    });
    _fetch(page);
  }

  Future<void> _fetch(int page) async {
    final generation = _generation;
    try {
      final result = await widget.fetch(page);
      if (!mounted || generation != _generation) return;
      setState(() => _accept(result));
      _checkNearEnd();
    } catch (e) {
      if (mounted && generation == _generation) setState(() => _error = e);
    } finally {
      if (mounted && generation == _generation) setState(() => _loading = false);
    }
  }

  void _loadMore() {
    if (_hasMore && !_loading) _load(_last!.page + 1);
  }

  void _onScroll() {
    final p = _position;
    if (p != null && p.hasContentDimensions && p.extentAfter < 600 && _error == null) _loadMore();
  }

  /// A short page may not fill the screen: check again once it is laid out.
  void _checkNearEnd() {
    if (!widget.autoLoad) return;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) _onScroll();
    });
  }

  @override
  Widget build(BuildContext context) {
    final first = _first;
    if (first == null) {
      if (_error != null && !_loading) return ErrorState(error: _error!, onRetry: () => _load(1));
      return widget.loading ?? const Padding(padding: EdgeInsets.all(Space.gutter), child: Skeleton(height: 120));
    }
    if (_items.isEmpty && !_hasMore) {
      return Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [?widget.header?.call(context, first), widget.empty?.call(context) ?? const SizedBox.shrink()],
      );
    }
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        ?widget.header?.call(context, first),
        if (widget.itemsBuilder != null)
          widget.itemsBuilder!(context, List.unmodifiable(_items))
        else
          for (final item in _items) widget.itemBuilder!(context, item),
        if (_error != null)
          _Footer(
            padding: widget.footerPadding,
            child: Column(
              children: [
                Text(errorMessage(_error!), style: CmType.meta(context.cm.fgMuted), textAlign: TextAlign.center),
                const SizedBox(height: 8),
                CmButton(label: 'Tekrar dene', variant: ButtonVariant.outline, onPressed: _loadMore),
              ],
            ),
          )
        else if (_hasMore)
          _Footer(
            padding: widget.footerPadding,
            child: CmButton(label: widget.moreLabel, variant: ButtonVariant.outline, expand: true, busy: _loading, onPressed: _loadMore),
          ),
      ],
    );
  }
}

class _Footer extends StatelessWidget {
  const _Footer({required this.padding, required this.child});
  final EdgeInsets padding;
  final Widget child;

  @override
  Widget build(BuildContext context) => Padding(padding: padding, child: child);
}
