import 'package:flutter/material.dart';

import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/text_blocks.dart';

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
                EditorialHeader(eyebrow: 'Son güncelleme: Ekim 2026', title: title, accent: accent),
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
              ],
            ),
          ),
        ),
      ],
    );
  }
}

const _privacy = [
  (
    'Hangi verileri işliyoruz?',
    [
      'Hesap bilgilerin: e-posta adresin, görünen adın ve şifren. Şifren yalnızca geri döndürülemez (hash’lenmiş) biçimde saklanır; kimse göremez.',
      'Kullanım verilerin: beğendiğin, beğenmediğin, izlediğin, izleyeceklerine eklediğin ve favorilediğin yapımlar, verdiğin puanlar, oluşturduğun listeler, takip ettiğin üyeler ve zevk profilin.',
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
  ('Cihazında saklananlar', ['Tema tercihin gibi ayarlar yalnızca cihazında saklanır, sunucuya gönderilmez.']),
  ('Üçüncü taraflar', ['Şifre sıfırlama e-postaları, e-posta gönderim hizmeti sağlayıcımız üzerinden iletilir.']),
  (
    'Ne kadar süre saklıyoruz?',
    [
      'Hesap ve kullanım verilerin, hesabını silene kadar saklanır.',
      'Hesabını sildiğinde hesabına bağlı tüm veriler hemen ve kalıcı olarak silinir.',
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
      'Oluşturduğun listelerin adları ve görünen adın başkalarına hakaret içermemeli, hukuka aykırı olmamalıdır.',
    ],
  ),
  (
    'İçerik ve veri kaynakları',
    [
      'Film ve dizi bilgileri ile görseller TMDB’den alınır ve ilgili hak sahiplerine aittir. Bu ürün TMDB API’sini kullanır ancak TMDB tarafından desteklenmez veya onaylanmaz. Senin oluşturduğun içerik (listeler, puanlar) sana aittir.',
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
