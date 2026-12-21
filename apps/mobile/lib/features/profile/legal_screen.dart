import 'package:flutter/material.dart';
import 'package:url_launcher/url_launcher.dart';

import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/theme/app_icons.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../data/config.dart';

enum LegalKind { privacy, terms }

/// The same documents as the web's /privacy and /terms (apps/web/src/features/legal), adapted to the app.
class LegalScreen extends StatelessWidget {
  const LegalScreen({super.key, required this.kind});
  final LegalKind kind;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final (title, accent, sections) = kind == LegalKind.privacy ? ('Gizlilik', 'Politikası', _privacy) : ('Kullanım', 'Koşulları', _terms);
    return CmPage(
      title: '$title $accent',
      slivers: [
        SliverToBoxAdapter(
          child: Gutter(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                EditorialHeader(eyebrow: 'Son güncelleme: Aralık 2026', title: title, accent: accent),
                const SizedBox(height: 28),
                for (final (heading, items) in sections) ...[
                  Semantics(header: true, child: Text(heading, style: CmType.section(c.fg))),
                  const SizedBox(height: 10),
                  for (final p in items)
                    Padding(
                      padding: const EdgeInsets.only(bottom: 10),
                      child: Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          if (items.length > 1)
                            Padding(
                              padding: const EdgeInsets.only(top: 9, right: 10),
                              child: Container(
                                width: 4,
                                height: 4,
                                decoration: BoxDecoration(color: c.fgMuted, shape: BoxShape.circle),
                              ),
                            ),
                          Expanded(child: Text(p, style: CmType.body(c.fgMuted, size: 15, height: 1.6))),
                        ],
                      ),
                    ),
                  const SizedBox(height: 22),
                ],
                if (AppConfig.contactEmail.isNotEmpty) ...[const _Contact(), const SizedBox(height: 32)],
                const TmdbCredit(),
                const SizedBox(height: 16),
              ],
            ),
          ),
        ),
      ],
    );
  }
}

/// Where members write to use their rights or ask about the terms.
class _Contact extends StatelessWidget {
  const _Contact();

  Future<void> _write(BuildContext context) async {
    final opened = await launchUrl(Uri(scheme: 'mailto', path: AppConfig.contactEmail)).catchError((_) => false);
    if (!opened && context.mounted) showMessage(context, 'E-posta uygulaması açılamadı. Adres: ${AppConfig.contactEmail}');
  }

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Semantics(header: true, child: Text('Bize ulaş', style: CmType.section(c.fg))),
        const SizedBox(height: 10),
        Text(
          'Verilerinle ilgili talepler ve sorular için: ${AppConfig.contactEmail}',
          style: CmType.body(c.fgMuted, size: 15, height: 1.6),
        ),
        const SizedBox(height: 12),
        CmButton(label: 'E-posta yaz', icon: AppIcons.mail, variant: ButtonVariant.outline, onPressed: () => _write(context)),
      ],
    );
  }
}

/// The attribution TMDB requires of every app that uses its API: its logo and the "not endorsed" notice.
class TmdbCredit extends StatelessWidget {
  const TmdbCredit({super.key});

  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.start,
    children: [
      Image.asset('assets/brand/tmdb.png', width: 123, height: 16, semanticLabel: 'The Movie Database (TMDB)'),
      const SizedBox(height: 12),
      Text(
        'Film ve dizi verileri ile görseller TMDB’den alınır. Bu ürün TMDB API’sini kullanır ancak TMDB tarafından '
        'desteklenmez veya onaylanmaz.',
        style: CmType.meta(context.cm.fgMuted),
      ),
    ],
  );
}

const _privacy = [
  (
    'Hangi verileri işliyoruz?',
    [
      'Hesap bilgilerin: e-posta adresin, görünen adın ve şifren. Şifren yalnızca geri döndürülemez (hash’lenmiş) biçimde saklanır; kimse göremez.',
      'Kullanım verilerin: beğendiğin, beğenmediğin, izlediğin, izleyeceklerine eklediğin ve favorilediğin yapımlar, verdiğin puanlar, yazdığın yorumlar, oluşturduğun listeler, takip ettiğin üyeler ve zevk profilin.',
      'Bildirimler ve engeller: bildirdiğin içerik, seçtiğin neden ve yazdığın not yalnızca inceleme için moderatörlerimizce görülür; engellediğin üyeler yalnızca sana görünür. Kimin bildirdiği ya da engellediği karşı tarafa söylenmez.',
      'Öneri kayıtları: sana hangi yapımların, hangi sırayla önerildiği. Bu kayıtlar 30 gün sonra otomatik silinir.',
      'Teknik veriler: güvenlik ve hata ayıklama için sunucu günlüklerinde IP adresin ve istek bilgileri tutulur.',
    ],
  ),
  (
    'Bu verileri neden kullanıyoruz?',
    [
      'Hesabını açmak, oturumunu yönetmek ve güvende tutmak (sözleşmenin kurulması ve ifası).',
      'Sana kişiselleştirilmiş öneriler sunmak ve kütüphaneni, listelerini ve zevk profilini göstermek.',
      'Şifre sıfırlama gibi hesabınla ilgili işlem e-postaları göndermek. Pazarlama e-postası göndermiyoruz.',
      'Hizmeti bozulmalara ve kötüye kullanıma karşı korumak (meşru menfaat).',
    ],
  ),
  (
    'Diğer üyeler neyi görür?',
    [
      'Görünen adın, yazdığın yorumlar ve o yapıma verdiğin puan herkese açıktır; seni takip edenler yeni yorumlarını akışlarında ve bildirimlerinde görür. Birini takip ettiğinde o kişi bunu bildirim olarak görür.',
      'İzlediklerin, beğenilerin, izleme listen ve listelerin gizlidir. Bir listeyi yalnızca sen “Bağlantıyla paylaş”ı açarsan bağlantıyı bilen herkes görebilir; paylaşımı istediğin an kapatabilirsin.',
    ],
  ),
  (
    'Cihazında saklananlar',
    [
      'Oturumunu açık tutan anahtar, cihazının güvenli deposunda (iOS Anahtar Zinciri, Android Keystore) saklanır; çıkış yaptığında silinir.',
      'Tema tercihin gibi ayarlar yalnızca cihazında saklanır, sunucuya gönderilmez.',
      'Uygulamada reklam, analiz ya da izleme aracı yoktur; verilerini reklam amacıyla kimseyle paylaşmıyoruz.',
    ],
  ),
  (
    'Üçüncü taraflar',
    [
      'Film ve dizi bilgileri ile görseller TMDB’den (The Movie Database) alınır. Afişler doğrudan TMDB’nin görsel sunucusundan yüklenir; bu sırada IP adresin TMDB’ye ulaşır. Hesap bilgilerini TMDB ile paylaşmayız.',
      'Fragmanlar YouTube’da açılır. “Fragman” düğmesine bastığında YouTube’a geçersin ve o andan itibaren YouTube’un kendi koşulları geçerlidir.',
      'Şifre sıfırlama e-postaları, e-posta gönderim hizmeti sağlayıcımız üzerinden iletilir.',
    ],
  ),
  (
    'Ne kadar süre saklıyoruz?',
    [
      'Hesap ve kullanım verilerin, hesabını silene kadar saklanır.',
      'Hesabını sildiğinde hesabına bağlı tüm veriler hemen ve kalıcı olarak silinir; felaket kurtarma yedeklerindeki kopyalar 14 günlük saklama süreleri dolunca silinir.',
      'Öneri kayıtları 30 gün, süresi dolan oturum kayıtları ve şifre sıfırlama bağlantıları kısa süre sonra otomatik silinir.',
    ],
  ),
  (
    'Haklarını nasıl kullanırsın?',
    [
      'KVKK’nın 11. maddesi uyarınca verilerine erişme, düzeltme, silme ve işlenmesine itiraz etme hakkına sahipsin. Bunların çoğunu doğrudan kendin yapabilirsin:',
      'Verilerine erişim: Ayarlar › Verilerimi indir.',
      'Düzeltme: görünen adını Ayarlar’dan güncelle.',
      'Silme: Ayarlar’dan hesabını kalıcı olarak sil.',
    ],
  ),
  (
    'Güvenlik',
    [
      'Bağlantılar şifrelenir, şifreler hash’lenerek saklanır, oturumlar kısa ömürlü anahtarlarla yönetilir ve giriş denemeleri sınırlandırılır. Hiçbir sistem tamamen risksizdir; bir güvenlik sorunu fark edersen bize bildirmeni rica ederiz.',
    ],
  ),
];

const _terms = [
  (
    'Hizmet',
    [
      'CineMatch, film ve dizileri keşfetmene, zevkine göre öneriler almana, kütüphane ve listeler oluşturmana yardım eden bir hizmettir. Öneriler bir tahmindir; her zaman isabetli olmayabilir. Hizmeti video izleme ya da dağıtma amacıyla sunmuyoruz.',
    ],
  ),
  (
    'Hesabın',
    [
      'Doğru bilgi vermeli ve şifreni gizli tutmalısın; hesabından yapılan işlemlerden sen sorumlusun.',
      'Bir hesabı yalnızca kendin için kullanırsın. Bir güvenlik ihlalinden şüphelenirsen şifreni hemen değiştir.',
      'Hesabını istediğin zaman Ayarlar’dan kalıcı olarak silebilirsin.',
    ],
  ),
  (
    'Kabul edilebilir kullanım',
    [
      'Hizmeti otomatik araçlarla aşırı yüklememeli, güvenlik önlemlerini aşmaya çalışmamalısın.',
      'Başkalarının hesaplarına erişmeye çalışmamalı, yasa dışı veya başkalarına zarar veren bir amaçla kullanmamalısın.',
    ],
  ),
  (
    'Topluluk kuralları',
    [
      'Yorumlarında, görünen adında ve paylaştığın listelerde hakaret, taciz, tehdit, nefret söylemi, cinsel içerik, spam, reklam ve hukuka aykırı içerik yasaktır; bunlara hiçbir şekilde izin vermeyiz.',
      'Başkalarının kişisel bilgilerini paylaşma; bir yapımın sürprizini bozan yorumları spoiler olarak işaretle.',
      'Uygunsuz bir yorumu, üyeyi ya da listeyi “Bildir” ile bize iletebilir, bir üyeyi “Engelle” ile tamamen görünmez yapabilirsin.',
      'Bildirimleri 24 saat içinde inceleriz. Kurallara aykırı içeriği kaldırır, kuralları çiğneyen üyelerin hesabını askıya alırız.',
    ],
  ),
  (
    'İçerik ve veri kaynakları',
    [
      'Film ve dizi bilgileri ile görseller TMDB’den alınır ve ilgili hak sahiplerine aittir. Bu ürün TMDB API’sini kullanır ancak TMDB tarafından desteklenmez veya onaylanmaz. Senin oluşturduğun içerik (yorumlar, listeler, puanlar) sana aittir.',
    ],
  ),
  (
    'Sorumluluk',
    [
      'Hizmeti “olduğu gibi” sunuyoruz; kesintisiz ya da hatasız çalışacağını garanti edemeyiz. Yasaların izin verdiği ölçüde, hizmetin kullanımından doğan dolaylı zararlardan sorumlu değiliz.',
    ],
  ),
  (
    'Değişiklikler ve fesih',
    [
      'Koşulları ya da hizmeti güncelleyebiliriz; önemli değişiklikleri uygulama içinde duyururuz. Koşulları ihlal eden hesapları askıya alma veya kapatma hakkımız saklıdır.',
    ],
  ),
  ('Uygulanacak hukuk', ['Bu koşullara Türkiye Cumhuriyeti hukuku uygulanır.']),
];
