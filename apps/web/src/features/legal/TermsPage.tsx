import { Link } from 'react-router'
import { routes } from '@/shared/config/routes'
import { LegalDocument } from './LegalDocument'
import { LEGAL_UPDATED } from './PrivacyPage'

export function TermsPage() {
  return (
    <LegalDocument
      eyebrow="Yasal"
      title="Kullanım Koşulları"
      updated={LEGAL_UPDATED}
      intro="CineMatch’i kullanarak aşağıdaki koşulları kabul etmiş olursun. Kısa tuttuk; anlamadığın bir şey olursa bize yaz."
      sections={[
        {
          heading: 'Hizmet',
          body: <p>CineMatch, film ve dizileri keşfetmene, zevkine göre öneriler almana, kütüphane ve listeler oluşturmana yardım eden bir hizmettir. Öneriler bir tahmindir; her zaman isabetli olmayabilir. Hizmeti video izleme ya da dağıtma amacıyla sunmuyoruz.</p>,
        },
        {
          heading: 'Hesabın',
          body: (
            <ul>
              <li>Doğru bilgi vermeli ve şifreni gizli tutmalısın; hesabından yapılan işlemlerden sen sorumlusun.</li>
              <li>Bir hesabı yalnızca kendin için kullanırsın. Bir güvenlik ihlalinden şüphelenirsen şifreni hemen değiştir.</li>
              <li>Hesabını istediğin zaman <Link to={routes.settings} className="text-fg underline underline-offset-4">Ayarlar</Link> sayfasından kalıcı olarak silebilirsin.</li>
            </ul>
          ),
        },
        {
          heading: 'Kabul edilebilir kullanım',
          body: (
            <ul>
              <li>Hizmeti otomatik araçlarla aşırı yüklememeli, güvenlik önlemlerini aşmaya çalışmamalısın.</li>
              <li>Başkalarının hesaplarına erişmeye çalışmamalı, yasa dışı veya başkalarına zarar veren bir amaçla kullanmamalısın.</li>
            </ul>
          ),
        },
        {
          heading: 'Topluluk kuralları',
          body: (
            <ul>
              <li>Yorumlarında, görünen adında ve paylaştığın listelerde hakaret, taciz, tehdit, nefret söylemi, cinsel içerik, spam, reklam ve hukuka aykırı içerik yasaktır; bunlara hiçbir şekilde izin vermeyiz.</li>
              <li>Başkalarının kişisel bilgilerini paylaşma; bir yapımın sürprizini bozan yorumları spoiler olarak işaretle.</li>
              <li>Uygunsuz bir yorumu, üyeyi ya da listeyi “Bildir” ile bize iletebilir, bir üyeyi “Engelle” ile tamamen görünmez yapabilirsin.</li>
              <li>Bildirimleri 24 saat içinde inceleriz. Kurallara aykırı içeriği kaldırır, kuralları çiğneyen üyelerin hesabını askıya alırız.</li>
            </ul>
          ),
        },
        {
          heading: 'İçerik ve veri kaynakları',
          body: <p>Film ve dizi bilgileri ile görseller TMDB’den alınır ve ilgili hak sahiplerine aittir. Bu ürün TMDB API’sini kullanır ancak TMDB tarafından desteklenmez veya onaylanmaz. Senin oluşturduğun içerik (yorumlar, listeler, puanlar) sana aittir; bunları hizmeti sunmak için kullanmamıza izin vermiş olursun.</p>,
        },
        {
          heading: 'Sorumluluk',
          body: <p>Hizmeti “olduğu gibi” sunuyoruz; kesintisiz ya da hatasız çalışacağını garanti edemeyiz. Yasaların izin verdiği ölçüde, hizmetin kullanımından doğan dolaylı zararlardan sorumlu değiliz.</p>,
        },
        {
          heading: 'Değişiklikler ve fesih',
          body: <p>Koşulları ya da hizmeti güncelleyebiliriz; önemli değişiklikleri uygulama içinde duyururuz. Koşulları ihlal eden hesapları askıya alma veya kapatma hakkımız saklıdır. Verilerin nasıl işlendiği için <Link to={routes.privacy} className="text-fg underline underline-offset-4">Gizlilik Politikası</Link>’na bak.</p>,
        },
        {
          heading: 'Uygulanacak hukuk',
          body: <p>Bu koşullara Türkiye Cumhuriyeti hukuku uygulanır.</p>,
        },
      ]}
    />
  )
}
