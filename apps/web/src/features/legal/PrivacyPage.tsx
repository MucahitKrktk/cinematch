import { Link } from 'react-router'
import { env } from '@/shared/config/env'
import { routes } from '@/shared/config/routes'
import { LegalDocument } from './LegalDocument'

export const LEGAL_UPDATED = '21 Aralık 2026'

export function PrivacyPage() {
  return (
    <LegalDocument
      eyebrow="Yasal"
      title="Gizlilik Politikası"
      updated={LEGAL_UPDATED}
      intro="CineMatch, sana film ve dizi önerebilmek için yalnızca gerekli verileri işler. Bu sayfa hangi verileri neden tuttuğumuzu, ne kadar süre sakladığımızı ve haklarını nasıl kullanabileceğini anlatır (6698 sayılı KVKK kapsamında)."
      sections={[
        {
          heading: 'Hangi verileri işliyoruz?',
          body: (
            <ul>
              <li><strong>Hesap bilgilerin:</strong> e-posta adresin, görünen adın ve şifren. Şifren yalnızca geri döndürülemez (hash’lenmiş) biçimde saklanır; kimse göremez.</li>
              <li><strong>Kullanım verilerin:</strong> beğendiğin, beğenmediğin, izlediğin, izleyeceklerine eklediğin ve favorilediğin yapımlar, verdiğin puanlar, yazdığın yorumlar, oluşturduğun listeler, takip ettiğin üyeler ve zevk profilin.</li>
              <li><strong>Bildirimler ve engeller:</strong> bildirdiğin içerik, seçtiğin neden ve yazdığın not yalnızca inceleme için moderatörlerimizce görülür; engellediğin üyeler yalnızca sana görünür. Kimin bildirdiği ya da engellediği karşı tarafa söylenmez.</li>
              <li><strong>Öneri kayıtları:</strong> sana hangi yapımların, hangi sırayla önerildiği. Bu kayıtlar 30 gün sonra otomatik silinir.</li>
              <li><strong>Teknik veriler:</strong> güvenlik ve hata ayıklama için sunucu günlüklerinde IP adresin ve istek bilgileri tutulur.</li>
            </ul>
          ),
        },
        {
          heading: 'Bu verileri neden kullanıyoruz?',
          body: (
            <ul>
              <li>Hesabını açmak, oturumunu yönetmek ve güvende tutmak (sözleşmenin kurulması ve ifası).</li>
              <li>Sana kişiselleştirilmiş öneriler sunmak ve kütüphaneni, listelerini ve zevk profilini göstermek.</li>
              <li>Şifre sıfırlama gibi hesabınla ilgili işlem e-postaları göndermek. Pazarlama e-postası göndermiyoruz.</li>
              <li>Hizmeti bozulmalara ve kötüye kullanıma karşı korumak (meşru menfaat).</li>
            </ul>
          ),
        },
        {
          heading: 'Diğer üyeler neyi görür?',
          body: (
            <>
              <p>
                Görünen adın, yazdığın yorumlar ve o yapıma verdiğin puan herkese açıktır; seni takip edenler yeni yorumlarını akışlarında ve bildirimlerinde görür. Birini takip ettiğinde o kişi bunu bildirim olarak görür.
              </p>
              <p>
                İzlediklerin, beğenilerin, izleme listen ve listelerin gizlidir. Bir listeyi yalnızca sen <strong>“Bağlantıyla paylaş”</strong>ı açarsan, bağlantıyı bilen herkes (hesabı olmayanlar dahil) o listenin adını, açıklamasını, yapımlarını ve görünen adını görebilir; paylaşımı istediğin an kapatabilirsin.
              </p>
            </>
          ),
        },
        {
          heading: 'Çerezler ve izleme',
          body: (
            <>
              <p>
                CineMatch yalnızca bir <strong>zorunlu çerez</strong> kullanır: oturumunu açık tutan, JavaScript’in erişemediği (httpOnly) bir oturum çerezi. Reklam, analiz ya da izleme çerezi kullanmıyoruz; verilerini reklam amacıyla kimseyle paylaşmıyoruz.
              </p>
              <p>Tema tercihin gibi ayarlar yalnızca tarayıcında saklanır, sunucuya gönderilmez.</p>
            </>
          ),
        },
        {
          heading: 'Üçüncü taraflar',
          body: (
            <>
              <p>
                Film ve dizi bilgileri ile görseller <strong>TMDB</strong>’den (The Movie Database) alınır. Afişler tarayıcın tarafından doğrudan TMDB’nin görsel sunucusundan yüklenir; bu sırada IP adresin TMDB’ye ulaşır. Hesap bilgilerini TMDB ile paylaşmayız. Bu ürün TMDB API’sini kullanır ancak TMDB tarafından desteklenmez veya onaylanmaz. Fragmanlar <strong>YouTube</strong>’un gizlilik odaklı oynatıcısıyla gösterilir; oynatıcı yalnızca “Fragman” düğmesine bastığında yüklenir ve o andan itibaren YouTube’un kendi koşulları geçerlidir.
              </p>
              <p>Şifre sıfırlama e-postaları, e-posta gönderim hizmeti sağlayıcımız üzerinden iletilir.</p>
            </>
          ),
        },
        {
          heading: 'Ne kadar süre saklıyoruz?',
          body: (
            <ul>
              <li>Hesap ve kullanım verilerin, hesabını silene kadar saklanır.</li>
              <li>Hesabını sildiğinde hesabına bağlı tüm veriler hemen ve kalıcı olarak silinir; felaket kurtarma yedeklerindeki kopyalar 14 günlük saklama süreleri dolunca silinir.</li>
              <li>Öneri kayıtları 30 gün, süresi dolan oturum kayıtları ve şifre sıfırlama bağlantıları kısa süre sonra otomatik silinir.</li>
            </ul>
          ),
        },
        {
          heading: 'Haklarını nasıl kullanırsın?',
          body: (
            <>
              <p>KVKK’nın 11. maddesi uyarınca verilerine erişme, düzeltme, silme ve işlenmesine itiraz etme hakkına sahipsin. Bunların çoğunu doğrudan kendin yapabilirsin:</p>
              <ul>
                <li>
                  <strong>Verilerine erişim:</strong> <Link to={routes.settings} className="text-fg underline underline-offset-4">Ayarlar</Link> sayfasından tüm verilerini JSON dosyası olarak indir.
                </li>
                <li><strong>Düzeltme:</strong> görünen adını Ayarlar sayfasından güncelle.</li>
                <li><strong>Silme:</strong> Ayarlar sayfasından hesabını kalıcı olarak sil.</li>
              </ul>
              {env.VITE_CONTACT_EMAIL && (
                <p>
                  Diğer talepler ve sorular için: <a href={`mailto:${env.VITE_CONTACT_EMAIL}`} className="text-fg underline underline-offset-4">{env.VITE_CONTACT_EMAIL}</a>
                </p>
              )}
            </>
          ),
        },
        {
          heading: 'Güvenlik',
          body: <p>Bağlantılar şifrelenir, şifreler hash’lenerek saklanır, oturumlar kısa ömürlü anahtarlarla yönetilir ve giriş denemeleri sınırlandırılır. Hiçbir sistem tamamen risksizdir; bir güvenlik sorunu fark edersen bize bildirmeni rica ederiz.</p>,
        },
        {
          heading: 'Değişiklikler',
          body: (
            <p>
              Bu politikayı güncellersek yukarıdaki tarihi değiştiririz. Önemli değişiklikleri uygulama içinde duyururuz. Kullanım şartları için <Link to={routes.terms} className="text-fg underline underline-offset-4">Kullanım Koşulları</Link>’na bak.
            </p>
          ),
        },
      ]}
    />
  )
}
