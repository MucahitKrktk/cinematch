import 'package:flutter/cupertino.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';

/// Platform-appropriate icons by meaning.
///
/// iOS: the Cupertino icon font (cupertino_icons, MIT) whose glyphs follow SF Symbols' design language — real SF Symbols
/// can only be drawn by Apple's native frameworks and their licence limits them to Apple platforms, so none are bundled.
/// Android: Material icons from the Flutter SDK (Apache 2.0), rounded outline set; selected states use the filled glyph.
abstract final class AppIcons {
  static bool get _ios => defaultTargetPlatform == TargetPlatform.iOS || defaultTargetPlatform == TargetPlatform.macOS;
  static IconData _p(IconData ios, IconData android) => _ios ? ios : android;

  // ---- navigation & chrome ----------------------------------------------------------------------------------------
  /// Back in a navigation stack (never used to dismiss a modal; that is [close]).
  static IconData get back => _p(CupertinoIcons.chevron_back, Icons.arrow_back_rounded);

  /// Dismisses a modal / full-screen flow.
  static IconData get close => _p(CupertinoIcons.xmark, Icons.close_rounded);
  static IconData get disclosure => _p(CupertinoIcons.chevron_forward, Icons.chevron_right_rounded);
  static IconData get expand => _p(CupertinoIcons.chevron_down, Icons.expand_more_rounded);
  static IconData get forward => _p(CupertinoIcons.arrow_right, Icons.arrow_forward_rounded);
  static IconData get towardLeft => _p(CupertinoIcons.arrow_left, Icons.arrow_back_rounded);
  static IconData get towardUp => _p(CupertinoIcons.arrow_up, Icons.arrow_upward_rounded);
  static IconData get towardRight => _p(CupertinoIcons.arrow_right, Icons.arrow_forward_rounded);
  static IconData get open => _p(CupertinoIcons.arrow_up_right, Icons.north_east_rounded);
  static IconData get search => _p(CupertinoIcons.search, Icons.search_rounded);
  static IconData get noResults => _p(CupertinoIcons.search, Icons.search_off_rounded);
  static IconData get clear => _p(CupertinoIcons.xmark_circle_fill, Icons.cancel_rounded);

  /// The standard filter glyph (three lines decreasing in width; HIG, Icons › Standard icons).
  static IconData get filters => _p(CupertinoIcons.line_horizontal_3_decrease, Icons.tune_rounded);
  static IconData get settings => _p(CupertinoIcons.gear, Icons.settings_outlined);
  static IconData get info => _p(CupertinoIcons.info_circle, Icons.info_outline_rounded);
  static IconData get alert => _p(CupertinoIcons.exclamationmark_circle, Icons.error_outline_rounded);
  static IconData get success => _p(CupertinoIcons.checkmark_circle, Icons.check_circle_outline_rounded);
  static IconData get offline => _p(CupertinoIcons.wifi_slash, Icons.wifi_off_rounded);
  static IconData get refresh => _p(CupertinoIcons.arrow_clockwise, Icons.refresh_rounded);
  static IconData get undo => _p(CupertinoIcons.arrow_uturn_left, Icons.undo_rounded);
  static IconData get help => _p(CupertinoIcons.question_circle, Icons.help_outline_rounded);
  static IconData get more => _p(CupertinoIcons.ellipsis, Icons.more_horiz_rounded);
  static IconData get history => _p(CupertinoIcons.clock, Icons.history_rounded);

  // ---- tabs (outline when idle, filled when selected) -----------------------------------------------------------
  static IconData home({bool selected = false}) =>
      selected ? _p(CupertinoIcons.house_fill, Icons.home_rounded) : _p(CupertinoIcons.house, Icons.home_outlined);
  static IconData discover({bool selected = false}) =>
      selected ? _p(CupertinoIcons.compass_fill, Icons.explore_rounded) : _p(CupertinoIcons.compass, Icons.explore_outlined);

  /// The app's own glyph on both platforms: a film card being pushed aside from the one behind it
  /// (`tool/make_icon_font.py`).
  static IconData swipe({bool selected = false}) => selected ? _swipeFill : _swipe;
  static const _swipe = IconData(0xE900, fontFamily: 'CineIcons');
  static const _swipeFill = IconData(0xE901, fontFamily: 'CineIcons');
  static IconData library({bool selected = false}) =>
      selected ? _p(CupertinoIcons.bookmark_fill, Icons.bookmark_rounded) : _p(CupertinoIcons.bookmark, Icons.bookmark_border_rounded);
  static IconData profile({bool selected = false}) =>
      selected ? _p(CupertinoIcons.person_fill, Icons.person_rounded) : _p(CupertinoIcons.person, Icons.person_outline_rounded);

  // ---- actions & states -------------------------------------------------------------------------------------------
  static IconData get check => _p(CupertinoIcons.checkmark, Icons.check_rounded);
  static IconData get add => _p(CupertinoIcons.plus, Icons.add_rounded);
  static IconData get remove => _p(CupertinoIcons.xmark, Icons.close_rounded);
  static IconData get edit => _p(CupertinoIcons.pencil, Icons.edit_outlined);
  static IconData get compose => _p(CupertinoIcons.square_pencil, Icons.rate_review_outlined);
  static IconData get delete => _p(CupertinoIcons.trash, Icons.delete_outline_rounded);
  static IconData get copy => _p(CupertinoIcons.doc_on_doc, Icons.content_copy_rounded);
  static IconData get download => _p(CupertinoIcons.square_arrow_down, Icons.download_rounded);
  static IconData get play => _p(CupertinoIcons.play_fill, Icons.play_arrow_rounded);
  static IconData get logout => _p(CupertinoIcons.square_arrow_right, Icons.logout_rounded);
  static IconData get lock => _p(CupertinoIcons.lock, Icons.lock_outline_rounded);
  static IconData get privacy => _p(CupertinoIcons.checkmark_shield, Icons.verified_user_outlined);
  static IconData get document => _p(CupertinoIcons.doc_text, Icons.description_outlined);
  static IconData get flag => _p(CupertinoIcons.flag, Icons.outlined_flag_rounded);
  static IconData get flagged => _p(CupertinoIcons.flag_fill, Icons.flag_rounded);

  static IconData get watchlist => _p(CupertinoIcons.bookmark, Icons.bookmark_border_rounded);
  static IconData get watchlistOn => _p(CupertinoIcons.bookmark_fill, Icons.bookmark_added_rounded);
  static IconData get watched => _p(CupertinoIcons.eye, Icons.visibility_outlined);
  static IconData get hidden => _p(CupertinoIcons.eye_slash, Icons.visibility_off_outlined);
  static IconData get like => _p(CupertinoIcons.heart, Icons.favorite_border_rounded);
  static IconData get likeOn => _p(CupertinoIcons.heart_fill, Icons.favorite_rounded);
  static IconData get forMe => _p(CupertinoIcons.hand_thumbsup_fill, Icons.thumb_up_rounded);
  static IconData get notForMe => _p(CupertinoIcons.xmark, Icons.close_rounded);
  static IconData get dislike => _p(CupertinoIcons.hand_thumbsdown, Icons.thumb_down_outlined);
  static IconData get dislikeOn => _p(CupertinoIcons.hand_thumbsdown_fill, Icons.thumb_down_rounded);
  static IconData get addToList => _p(CupertinoIcons.rectangle_stack_badge_plus, Icons.playlist_add_rounded);
  static IconData get list => _p(CupertinoIcons.rectangle_stack, Icons.video_library_outlined);
  static IconData get star => _p(CupertinoIcons.star, Icons.star_border_rounded);
  static IconData get starOn => _p(CupertinoIcons.star_fill, Icons.star_rounded);
  static IconData get reviews => _p(CupertinoIcons.text_bubble, Icons.chat_bubble_outline_rounded);
  static IconData get match => _p(CupertinoIcons.scope, Icons.track_changes_rounded);
  static IconData get bell => _p(CupertinoIcons.bell, Icons.notifications_none_rounded);
  static IconData get people => _p(CupertinoIcons.person_2, Icons.group_outlined);
  static IconData get mail => _p(CupertinoIcons.mail, Icons.mail_outline_rounded);
  static IconData get follow => _p(CupertinoIcons.person_badge_plus, Icons.person_add_alt_1_outlined);
  static IconData get noPerson => _p(CupertinoIcons.person_badge_minus, Icons.person_off_outlined);
  static IconData get taste => _p(CupertinoIcons.sparkles, Icons.insights_rounded);

  // ---- catalogue ----------------------------------------------------------------------------------------------------
  static IconData get film => _p(CupertinoIcons.film, Icons.movie_outlined);
  static IconData get series => _p(CupertinoIcons.tv, Icons.tv_rounded);
  static IconData get trending => _p(CupertinoIcons.chart_bar, Icons.trending_up_rounded);
  static IconData get topRated => _p(CupertinoIcons.star, Icons.star_border_rounded);
  static IconData get fresh => _p(CupertinoIcons.sparkles, Icons.auto_awesome_outlined);
  static IconData get gem => _p(CupertinoIcons.rosette, Icons.diamond_outlined);
  static IconData get clock => _p(CupertinoIcons.clock, Icons.schedule_rounded);
  static IconData get hourglass => _p(CupertinoIcons.hourglass, Icons.hourglass_empty_rounded);
  static IconData get anyLength => _p(CupertinoIcons.infinite, Icons.all_inclusive_rounded);
  static IconData get shuffle => _p(CupertinoIcons.shuffle, Icons.shuffle_rounded);
  static IconData get calendar => _p(CupertinoIcons.calendar, Icons.calendar_today_outlined);

  // ---- moods --------------------------------------------------------------------------------------------------------
  static IconData get calm => _p(CupertinoIcons.sun_haze, Icons.wb_twilight_rounded);
  static IconData get thrilling => _p(CupertinoIcons.bolt, Icons.bolt_rounded);
  static IconData get thoughtful => _p(CupertinoIcons.lightbulb, Icons.lightbulb_outline_rounded);
  static IconData get fun => _p(CupertinoIcons.smiley, Icons.sentiment_satisfied_alt_outlined);
  static IconData get romantic => _p(CupertinoIcons.heart, Icons.favorite_border_rounded);
  static IconData get dark => _p(CupertinoIcons.moon_stars, Icons.nights_stay_outlined);
}
