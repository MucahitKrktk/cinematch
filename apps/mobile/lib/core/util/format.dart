import '../../data/models.dart';
import '../theme/typography.dart';

/// Formatting rules shared with the web (apps/web/src/entities/media/format.ts).
String? formatRuntime(int? minutes) {
  if (minutes == null || minutes <= 0) return null;
  final h = minutes ~/ 60, m = minutes % 60;
  if (h == 0) return '${m}dk';
  return m == 0 ? '${h}s' : '${h}s ${m}dk';
}

String formatRating(double v) => v.toStringAsFixed(1);

/// "2014 · 2s 49dk" for films, "2024 · Dizi" for series.
String formatMeta(MediaSummary m) => [
  if (m.year != null) '${m.year}',
  m.type == MediaType.tvShow ? 'Dizi' : formatRuntime(m.runtimeMinutes),
].whereType<String>().join(' · ');

String formatYearType(MediaSummary m) => [if (m.year != null) '${m.year}', m.type.label].join(' · ');

String formatGenres(List<String> genres, [int max = 3]) => genres.take(max).join(' · ');

String formatMatch(int percent) => '%$percent eşleşme';

String formatCount(int n) {
  if (n < 1000) return '$n';
  final s = n.toString();
  final buf = StringBuffer();
  for (var i = 0; i < s.length; i++) {
    if (i > 0 && (s.length - i) % 3 == 0) buf.write('.');
    buf.write(s[i]);
  }
  return buf.toString();
}

String initials(String name) {
  final parts = name.trim().split(RegExp(r'\s+')).where((p) => p.isNotEmpty).toList();
  if (parts.isEmpty) return '?';
  final first = parts.first[0];
  final last = parts.length > 1 ? parts.last[0] : '';
  return trUpper('$first$last');
}

const _months = ['Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', 'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık'];

String monthYear(DateTime d) => '${_months[d.month - 1]} ${d.year}';

String relativeTime(DateTime t, {DateTime? now}) {
  final diff = (now ?? DateTime.now()).difference(t);
  if (diff.inMinutes < 1) return 'az önce';
  if (diff.inHours < 1) return '${diff.inMinutes} dakika önce';
  if (diff.inDays < 1) return '${diff.inHours} saat önce';
  if (diff.inDays < 7) return '${diff.inDays} gün önce';
  if (diff.inDays < 30) return '${diff.inDays ~/ 7} hafta önce';
  if (diff.inDays < 365) return '${diff.inDays ~/ 30} ay önce';
  return '${diff.inDays ~/ 365} yıl önce';
}

String _lower(String s) => trLower(s);

String _capitalise(String s) => s.isEmpty ? s : trUpper(s.substring(0, 1)) + s.substring(1);

String _joinGenres(List<String> genres) {
  final names = genres.map(_lower).toList();
  if (names.isEmpty) return '';
  return names.length > 1 ? '${names.sublist(0, names.length - 1).join(', ')} ve ${names.last}' : names.first;
}

/// Turkish sentence for the API's structured reason (apps/web/src/entities/recommendation/reasonText.ts).
String reasonText(RecommendationReason r, MatchConfidence c) {
  final sentence = switch (r.kind) {
    ReasonKind.tasteMatch when r.genres.isNotEmpty =>
      r.similarTitle != null
          ? '${_capitalise(_joinGenres(r.genres))} yapımlarını seviyorsun ve ${r.similarTitle} gibi yapımları beğendin.'
          : '${_capitalise(_joinGenres(r.genres))} yapımlarını seviyorsun.',
    ReasonKind.tasteMatch => 'Beğendiğin yapımlara benziyor.',
    // No case endings on titles: they would depend on how the title is pronounced.
    ReasonKind.becauseYouLiked when r.likedTitles.isNotEmpty =>
      '${r.likedTitles.length > 1 ? 'Bunları' : 'Bunu'} beğendiğin için: ${r.likedTitles.join(' ve ')}.',
    ReasonKind.becauseYouLiked => 'Beğendiğin yapımlara benziyor.',
    ReasonKind.exploration =>
      r.genres.isNotEmpty
          ? 'Keşif önerisi: ${_lower(r.genres.first)} tarafında yeni bir şey dene.'
          : 'Keşif önerisi: zevkinin biraz dışına çık.',
    ReasonKind.highlyRated => 'Yüksek puanlı ve çok sevilen bir yapım.',
    ReasonKind.popular => 'Bu aralar çok konuşuluyor.',
  };
  return c == MatchConfidence.none || c == MatchConfidence.low ? '$sentence Seni tanıdıkça bu oran netleşecek.' : sentence;
}

(String, String) progressCopy(MatchConfidence c) => switch (c) {
  MatchConfidence.high => ('Seni iyi tanıyoruz', 'Öneriler artık zevkine göre şekilleniyor.'),
  MatchConfidence.medium => ('Zevkin netleşiyor', 'Her kararın önerilerini biraz daha keskinleştiriyor.'),
  _ => ('Zevkini tanıyoruz…', 'Daha iyi öneriler için birkaç yapım daha değerlendir.'),
};

String fullDate(DateTime d) => '${d.day} ${_months[d.month - 1]} ${d.year}';

/// Whole years between two dates.
int yearsBetween(DateTime from, DateTime to) {
  final years = to.year - from.year;
  return (to.month < from.month || (to.month == from.month && to.day < from.day)) ? years - 1 : years;
}

/// "18 Aralık 1963 (62 yaşında)" · "… – 14 Ocak 2016 (69 yaşında öldü)"; null without a birthday.
String? lifeLine(DateTime? birthday, DateTime? deathday, {DateTime? now}) {
  if (birthday == null) return null;
  return deathday != null
      ? '${fullDate(birthday)} – ${fullDate(deathday)} (${yearsBetween(birthday, deathday)} yaşında öldü)'
      : '${fullDate(birthday)} (${yearsBetween(birthday, now ?? DateTime.now())} yaşında)';
}
