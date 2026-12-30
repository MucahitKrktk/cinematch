import 'package:flutter/foundation.dart';

import '../../app/app_state.dart';
import '../../data/models.dart';

class SwipeRecord {
  const SwipeRecord(this.item, this.decision, {this.loved = false});
  final Recommended item;
  final SwipeDecision decision;

  /// "Zaten izledim", then "Sevdin mi?": yes.
  final bool loved;
}

/// Deck logic for Film Kaydır, independent of widgets so it can be tested:
/// batches of [batchSize], prefetch when [prefetchAt] cards remain, every seen id excluded from the next batch,
/// one-step undo, a summary every [summaryEvery] decisions, and a type filter whose stale answers never reach the deck.
class SwipeController extends ChangeNotifier {
  SwipeController(this.app, {this.batchSize = 10, this.prefetchAt = 3, this.summaryEvery = 10});

  final AppState app;
  final int batchSize;
  final int prefetchAt;
  final int summaryEvery;

  SwipeTypeFilter type = SwipeTypeFilter.all;
  final List<Recommended> deck = [];
  final List<SwipeRecord> history = [];
  final Set<String> _seen = {};
  bool hasMore = true;
  bool loading = false;
  Object? error;
  MatchConfidence confidence = MatchConfidence.none;
  MatchConfidence? _startConfidence;
  int _ticket = 0;

  /// Decisions since the last summary; the summary shows when it reaches [summaryEvery].
  int sinceSummary = 0;
  bool get showSummary => sinceSummary >= summaryEvery;

  /// The first summary of someone still being learned: "Seni tanımaya başladım".
  bool get firstSummary => showSummary && history.length <= summaryEvery && _startConfidence != MatchConfidence.high;

  /// Up to two of this session's likes, the closest matches first.
  List<Recommended> get bestLikes {
    final liked = [
      for (final h in history)
        if (h.decision == SwipeDecision.liked) h.item,
    ]..sort((a, b) => b.match.percent.compareTo(a.match.percent));
    return liked.take(2).toList();
  }

  /// The three closest matches right now, asked fresh so the last decisions count; exploration cards stay out.
  Future<List<Recommended>> suggestions() async {
    final batch = await app.api.swipeBatch(batchSize, [..._seen], type);
    final picks = batch.items.where((i) => i.match.reason?.kind != ReasonKind.exploration).toList()
      ..sort((a, b) => b.match.percent.compareTo(a.match.percent));
    return picks.take(3).toList();
  }

  bool get finished => deck.isEmpty && !hasMore && !loading && error == null;

  Recommended? get top => deck.isEmpty ? null : deck.first;
  SwipeRecord? get last => history.isEmpty ? null : history.last;

  int count(SwipeDecision d) => history.where((h) => h.decision == d).length;

  Future<void> start() => _fetch(reset: true);

  Future<void> setType(SwipeTypeFilter next) async {
    if (next == type) return;
    type = next;
    await _fetch(reset: true);
  }

  Future<void> retry() => _fetch(reset: deck.isEmpty && history.isEmpty);

  Future<void> _fetch({bool reset = false}) async {
    final ticket = ++_ticket;
    if (reset) {
      deck.clear();
      hasMore = true;
    }
    loading = true;
    error = null;
    notifyListeners();
    try {
      final batch = await app.api.swipeBatch(batchSize, [..._seen, ...deck.map((d) => d.media.id)], type);
      // A newer request (e.g. the type changed meanwhile) owns the deck now.
      if (ticket != _ticket) return;
      for (final item in batch.items) {
        if (_seen.contains(item.media.id) || deck.any((d) => d.media.id == item.media.id)) continue;
        if (!_matchesType(item.media)) continue;
        deck.add(item);
      }
      hasMore = batch.hasMore;
      confidence = batch.confidence;
      _startConfidence ??= batch.confidence;
    } catch (e) {
      if (ticket != _ticket) return;
      error = e;
    } finally {
      if (ticket == _ticket) {
        loading = false;
        notifyListeners();
      }
    }
  }

  bool _matchesType(MediaSummary m) => switch (type) {
    SwipeTypeFilter.all => true,
    SwipeTypeFilter.movie => m.type == MediaType.movie,
    SwipeTypeFilter.tv => m.type == MediaType.tvShow,
  };

  /// Applies a decision to the top card. The card leaves the deck at once; if saving fails it comes back.
  Future<void> decide(SwipeDecision decision) async {
    final item = top;
    if (item == null) return;
    deck.removeAt(0);
    _seen.add(item.media.id);
    history.add(SwipeRecord(item, decision));
    sinceSummary++;
    notifyListeners();
    if (deck.length <= prefetchAt && hasMore && !loading) _fetch();
    try {
      await app.interact(item.media.id, switch (decision) {
        SwipeDecision.liked => InteractionAction.like,
        SwipeDecision.disliked => InteractionAction.dislike,
        SwipeDecision.watched => InteractionAction.watched,
        SwipeDecision.watchlistAdded => InteractionAction.watchlistAdd,
      }, source: InteractionSource.swipe);
    } catch (e) {
      history.removeWhere((h) => identical(h.item, item));
      _seen.remove(item.media.id);
      deck.insert(0, item);
      sinceSummary = sinceSummary > 0 ? sinceSummary - 1 : 0;
      notifyListeners();
      rethrow;
    }
  }

  /// The answer to "Sevdin mi?" after a title was marked as already watched; asking again takes it back.
  Future<void> toggleLoved() async {
    final record = last;
    if (record == null || record.decision != SwipeDecision.watched) return;
    void set(bool loved) {
      final i = history.indexWhere((h) => identical(h.item, record.item));
      if (i >= 0) history[i] = SwipeRecord(record.item, record.decision, loved: loved);
      notifyListeners();
    }

    set(!record.loved);
    try {
      await app.interact(
        record.item.media.id,
        record.loved ? InteractionAction.clearReaction : InteractionAction.like,
        source: InteractionSource.swipe,
      );
    } catch (_) {
      set(record.loved);
      rethrow;
    }
  }

  /// Puts the last card back on top and reverts what it did.
  Future<void> undo() async {
    final record = last;
    if (record == null) return;
    history.removeLast();
    _seen.remove(record.item.media.id);
    deck.insert(0, record.item);
    if (sinceSummary > 0) sinceSummary--;
    notifyListeners();
    if (record.loved) await app.interact(record.item.media.id, InteractionAction.clearReaction, source: InteractionSource.swipe);
    await app.interact(record.item.media.id, switch (record.decision) {
      SwipeDecision.liked || SwipeDecision.disliked => InteractionAction.clearReaction,
      SwipeDecision.watched => InteractionAction.unwatched,
      SwipeDecision.watchlistAdded => InteractionAction.watchlistRemove,
    }, source: InteractionSource.swipe);
  }

  void continueAfterSummary() {
    sinceSummary = 0;
    notifyListeners();
  }
}
