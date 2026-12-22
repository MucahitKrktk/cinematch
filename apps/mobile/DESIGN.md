# CineMatch mobil — tasarım notları

Kaynaklar: `docs/DESIGN_SYSTEM.md`, `apps/web/src/shared/styles/index.css` ve 2 Kasım 2026'da 390 px ve 1440 px genişlikte
çalıştırılıp incelenen web (izole üretim stack'i). Yeni bir kimlik yok: webin dili dokunmatik ekrana uyarlanıyor.

## Webden taşınan kurallar
- **Renk afişten gelir.** Arayüz neredeyse siyah (`canvas #0a0b0d`), sıcak kırık beyaz yazı (`fg #f3ece1`), sessiz gri
  (`fg-muted #a39d94`, `fg-subtle #8c867e`). Yüzeyler `surface #131418` / `surface-raised #1b1c21`; kenarlıklar beyaz %7 / %13.
  Açık tema da aynı tokenlarla (`#f5f2ec` tuval, `#1c1915` yazı, `#7d5f36` vurgu).
- **Afiş üstündeki metin** her zaman `media-scrim #08090b` geçişi üstünde, `media-fg #f5efe6` / `media-muted #c9c1b6`.
- **Vurgular:** krem ana eylem `#f3e9da` (ekranda bir tane), eşleşme `#6fdc9c` (%22 yeşil zemin), yıldız `#f4b740`,
  beğen `#3fbf7f`, beğenme `#e5484d`, izleme listesi `#4c8dff`. Neon, parıltı, yoğun gradyan yok.
- **Tipografi:** başlıklar Plus Jakarta Sans 600/700, italik yok (ikinci satır `emphasis #d9c7ad` rengiyle ayrılır; ölçek 34/28/22/18), sayılar ve arayüz Inter 400/500/600.
  Eyebrow 12 px büyük harf, geniş aralık; bölüm başlığı 22 px 600 + chevron; kart başlığı 16.5 px; meta 13 px; ayırıcı ` · `.
  Puan tek ondalık noktalı (`8.5`), süre `2s 49dk`, eşleşme `%96 eşleşme`. Sayılar tabular.
- **Biçim:** kart 10 px yarıçap, kontrol 12 px, düğme/çip/arama tamamen yuvarlak; 1 px ince kenarlık; gölge yalnızca dinlenen
  kartta hafif. Cam (yarı saydam + bulanık) yalnızca afiş üstündeki kontrollerde ve alt gezinmede.
- **Oranlar:** öneri kartı 1.18:1 (backdrop), trend kartı 1.37:1, keşif karosu 2.1:1, afiş 2:3, detay hero tam genişlik.
- **Hareket:** yavaş başlayıp yumuşak biten, kısa; zıplama yok. 90 / 160 / 240 / 420 ms; basınca 0.98 ölçek.
  Azaltılmış hareket tercihinde süreler sıfıra iner, karusel durur.

## Mobile uyarlama
- Kenar boşluğu 20 px, bölümler arası 40 px, başlık→içerik 16 px, kartlar arası 14 px (web mobil ölçüleri).
- Web'in üst çubuğu + yan menüsü yerine **yüzen alt gezinme**: 5 sekme — Ana Sayfa, Keşfet, Kaydır, Kütüphane, Profil.
  Kaydır sekmesi zaten var; ayrıca büyük orta düğme yok. Arama Keşfet'in içinde, Trendler ve "Bu akşam" Ana Sayfa'dan açılır,
  Listelerim Kütüphane'nin bir sekmesi, Takip/Ayarlar Profil'den.
- **Alt gezinme:** kenarlardan 12 px içeride, 64 px yükseklik, 18 px yarıçap, 1 px `line-strong` kenarlık, tuval rengi %78 +
  24 px bulanıklık. Seçili sekme: `overlay` arka plan + yazı `fg` + kalın etiket (yalnızca renge dayanmaz). Yüksek kontrast /
  bulanıklık kapalıyken %96 opak düz yüzey. Alt güvenli alan hesaba katılır; içerik çubuğun altında kaybolmaz (kabuk,
  `MediaQuery.padding.bottom` değerine çubuğun yüksekliğini ekler). Klavye açıkken ve tam ekran akışlarda (giriş,
  onboarding, "Bu akşam", oturum sonucu) çubuk gizlenir.
- **Tek el:** ana eylemler alt yarıda; Swipe'ın üç düğmesi baş parmak bölgesinde; "Bu akşam" seçenekleri ekranın alt yarısında.
- **Geri gezinme:** iOS kenardan kaydırma ve Android geri tuşu go_router yığınıyla çalışır; sekmeler kendi yığınını korur;
  sekmeye tekrar dokunmak yığının başına döner.

## Platform uyarlaması (Apple HIG, Kasım 2026 incelemesi)
- **İkonlar:** `lib/core/theme/app_icons.dart` anlamsal adlar. iOS: Cupertino ikon fontu (SF Symbols diline göre çizilmiş, MIT);
  gerçek SF Symbols yalnızca Apple'ın native çizimiyle ve Apple platformlarında kullanılabildiği için paketlenmedi.
  Android: Material ikonları. Sekmeler seçiliyken dolu glif kullanır.
- **Geri / kapat:** yığında geri = `chevron` (iOS) / ok (Android); modal ve sheet kapatma = `xmark`. Sheet'lerde sürükleme
  tutamacına ek olarak açık bir kapat düğmesi var. iOS'ta iç sayfa başlığı ortalanır, aramada "Vazgeç" sağda durur,
  onay diyalogları Cupertino uyarısıdır (yıkıcı eylem kırmızı), yükleme göstergesi ve yenileme Cupertino'dur.
- **Alt gezinme:** Liquid Glass'tan esinlenen, Flutter ile çizilmiş cam kapsül (native Liquid Glass değil; Flutter
  SDK'da bu malzeme yok). Bulanıklık + hafif doygunluk + renk tonu + ince kenar ışığı; seçim kapsülü sekmeye kayar,
  parmakla çubuk boyunca kaydırarak sekme seçilir, dokunuşta kısa sıkışma ve seçim titreşimi. Saydamlığı Azalt
  (iOS, AppDelegate'teki küçük kanal) veya Kontrastı Artır açıkken opak; Hareketi Azalt'ta animasyonsuz; erişilebilirlik
  yazı boyutlarında uzun basış büyük içerik görüntüleyicisini açar. Kaydırırken küçülme uygulanmadı (HIG bunu aksesuarlı
  sekme çubukları için tarif ediyor; burada okunabilirlik ve bulunabilirlik önce).
- **Büyük yazı:** hero ve karar sahneleri en az yükseklikte başlar, metin büyüdükçe uzar/kayar; 30 pt üstü
  başlıklar ve gövde metni tam ölçeklenir; düğmeler iki satıra geçebilir. Yalnızca sabit boyutlu görsel kutulardaki
  sayı/başlıklar (trend sırası, kaydırma kartı başlığı, avatar harfleri, topluluk puanı) en fazla 1,4× büyür — bu bizim
  tasarım kararımız, Apple kuralı değil. Büyük yazıda üst çubuk başlığı çubukta gösterilmez; sayfa içindeki tam boyutlu
  başlık kalır. Kapat düğmesinin iOS'ta solda olması yalnızca tek görünümlü sheet'ler içindir (HIG, Sheets).

## Hesapsız kullanım
Karşılama ekranındaki "Hesapsız göz at" uygulamayı misafir olarak açar (cihazda hatırlanır; çıkış yapınca karşılama ekranına dönülür). Ana Sayfa, Keşfet, arama, trendler, detay, kişi ve "Bu akşam" açıktır. Kaydır, Kütüphane ve Profil sekmeleri yerinde kalır ama ne işe yaradıklarını anlatan bir kapı gösterir (`GuestGate`). Kaydetme, puan, yorum, liste ve takip gibi işlemler ekranda bir giriş sayfası açar (`showSignInSheet`); hiçbir şey değişmiş gibi görünmez. Misafire eşleşme yüzdesi gösterilmez; Ana Sayfa'da rafın adı "Çok Sevilenler" olur ve tek bir davet kartı çıkar.

## Ekranlar
| Akış | Ekran |
|---|---|
| Giriş | Karşılama (afiş bandı + "İyi filmler / *doğru insanları bulur.*"), Giriş, Kayıt, Şifremi unuttum, Yeni şifre |
| Onboarding | 1) izlediklerini seç (2:3 afiş ızgarası) 2) nasıl buldun (beğendim / beğenmedim) → "Film zevkini *tanımaya başladık.*" |
| Ana Sayfa | Hero karusel + "Bana bir şey seç", ruh hali çipleri, Sana Özel Öneriler, İzleme listen, Bu Hafta Yükselenler, Keşfet karoları |
| Bu akşam | ruh hali → tür → süre (1 / 3 ilerleme), karar sahnesi, "Neden bu?", Başka bir şey seç, alternatifler |
| Keşfet | başlık, kısayollar, Tümü/Film/Dizi, Filtreler alt sayfası, etkin filtre çipleri, 2 sütun afiş ızgarası; Arama (yapımlar + kişiler, son aramalar); Trendler |
| Kaydır | Karışık/Film/Dizi, kart yığını (sürükledikçe yönün rengi, büyüyen simge ve kararın adı; ilgili düğme parlar), kartın altında sonuç satırı ve yazılı üç yön (← beğenmedim, ↑ izledim, → beğendim; dokunarak da seçilir; izleme listesi “…” menüsünde), geri al, oturum sonucu; ilk 10 kararda "Seni tanımaya başladım" özeti |
| Detay | hero, eylemler (fragman varsa "Fragmanı izle": YouTube'da açılır), Özet, Neden sana uygun?, Oyuncular ve Ekip, Detaylar, Nerede izlenir?, İzleyenler ne düşünüyor? (puan + yorumlar), Sana Benzer |
| Kişi | portre, roller, ad, doğum/yaş · doğum yeri, biyografi (devamını oku), Yapımları ızgarası; oyuncu kartları ve kişi araması buraya açılır (`/<sekme>/p/:id`) |
| Bildirimler | Ana Sayfa'daki zil (krem sayaç) → başlık, satırlar (avatar, tek cümle, zaman, "Yeni"); açılınca okundu sayılır (`/<sekme>/notifications`). Takip ekranında "Son paylaşımlar": takip edilenlerin yorumları |
| Kütüphane | İzlenecek / Beğenilen / İzlenen / Listeler; satır + geri al; liste detayı ve düzenleme |
| Profil | avatar, sayılar, Film DNA, Yorumlarım, Takip Ettiklerim, üye profili, Ayarlar, Gizlilik, Koşullar |

## Veri
`lib/data/api.dart` web'in kullandığı REST uçlarını yansıtan arayüz; modeller API alan adlarıyla aynı (`fromJson`).
Şimdilik `SampleApi` uygular: API geliştirme kataloğundaki 30 başlık (`assets/sample/catalog.json`, TMDB görsel yolları),
yapay gecikme, yerel durum. Kaydetme, beğenme, liste, takip, yorum yalnızca bu cihazdaki bellek durumunda çalışır ve
uygulama bunu açıkça söyler (karşılama ekranı ve Ayarlar > Prototip). "Nerede izlenir?" sağlayıcıları örnek veridir ve öyle
etiketlenir. Ayarlar > Prototip > "Çevrimdışı gibi davran" hata/çevrimdışı durumlarını gösterir.

## Simge ve açılış
Uygulama simgesi web logosunun işaretidir (krem `#f3e9da`, tuval `#0a0b0d` üstünde); iOS `AppIcon.appiconset` ve Android
`mipmap-*` aynı kaynaktan üretildi; Android 8+ uyarlanabilir simge kullanır (`mipmap-anydpi-v26`, vektör işaret + tuval zemini,
Android 13 temalı simge dahil). Açılış ekranı ve Android pencere arka planı tuval rengindedir (`@color/canvas`), ilk
kareden önce beyaz parlama olmaz.

## Fontlar
Plus Jakarta Sans ve Inter (SIL Open Font License 1.1), Google Fonts'tan statik TTF olarak `assets/fonts/` altında.

## Çalıştırma ve kontrol
- Gerçek API: `flutter run --dart-define=API_BASE_URL=http://localhost:5080/api/v1`. `localhost` cihazın kendisidir:
  iOS simülatöründe Mac'teki API'ye ulaşır; Android emülatöründe `http://10.0.2.2:5080/api/v1`, gerçek telefonda Mac'in
  yerel ağ adresi gerekir (API'nin o adreste dinlemesiyle). Adres verilmezse uygulama örnek veriye geçmez, nasıl
  başlatılacağını gösterir; sunucuya ulaşılamazsa hata gösterir.
- Liste paylaşımı: düzenleyicideki "Bağlantıyla paylaş" anahtarı; herkese açık listede "Bağlantıyı kopyala" web adresini (`/liste/{id}`) panoya alır. Adres `--dart-define=WEB_BASE_URL=…` ile verilir; verilmezse API'nin kök adresi kullanılır (üretimde site ve `/api` aynı adrestedir). Paylaşılan liste uygulama içinde açılmaz, web'de açılır.
- Örnek veri yalnızca `--dart-define=DEMO=true` ile (örnek üyeyle açılır, bellekte kalır).
- Gerçek cihaz (Mac ile aynı ağda):
  1. API telefondan erişilebilir dinlemeli: `ASPNETCORE_URLS=http://0.0.0.0:5080` (varsayılan yalnızca localhost);
     Mac'in adresi `ipconfig getifaddr en0`. macOS güvenlik duvarı sorarsa izin ver.
  2. iPhone: Xcode › Settings › Accounts'ta Apple ID, cihazda Geliştirici Modu açık; ekip `9X3DKH5V65`, paket
     `com.cinematch.cinematchMobile`. `flutter run -d <iPhone> --dart-define=API_BASE_URL=http://<Mac-IP>:5080/api/v1`.
     İlk bağlantıda iOS "Yerel Ağ" izni ister; izin verilmezse istekler bağlantı hatası olarak görünür.
  3. Android: USB hata ayıklama açık; `adb reverse tcp:5080 tcp:5080` ile `http://localhost:5080/api/v1` kullanılabilir
     (ya da `http://<Mac-IP>:5080/api/v1`; emülatörde `http://10.0.2.2:5080/api/v1`).
     `flutter run -d <cihaz> --dart-define=API_BASE_URL=…`.
  4. Release derlemesi için aynı `--dart-define` ile `--release`. Yayında API adresi `https://` olmalı.
- Android'de otomatik yedekleme kapalı (`allowBackup="false"`): şifreli anahtarlar yedekten dönünce çözülemez hale
  gelebiliyordu. iOS Keychain uygulama silinince kalır; yeniden kurulumdan sonraki ilk açılışta saklı oturum silinir.
- Şifre sıfırlama: `/reset-password` rotası token'ı hem `#token=` (e-posta bağlantısının biçimi) hem `?token=` olarak okur.
  E-postadaki bağlantı şimdilik web sitesinde açılır ve sıfırlama orada tamamlanır. Uygulama içinde tamamlamak
  için: web alan adında Universal Links (`apple-app-site-association`) ve App Links (`assetlinks.json`), uygulamada
  Associated Domains/intent-filter ve `/reset-password#token=…` bağlantısını okuyan rota gerekir (backend'in bağlantıyı
  bu alan adına yönlendirmesi dahil).
- Oturum: erişim token'ı yalnızca bellekte; yenileme token'ı (API'nin `cinematch_rt` çerezi) Keychain/Keystore'da
  (`flutter_secure_storage`), yalnızca `/auth` uçlarına gönderilir. Rehber bayrağı gibi gizli olmayan tercihler
  `shared_preferences`'ta. Çıkışta kişiye özel bellek önbelleği ve saklı oturum silinir.
- `flutter analyze`, `flutter test` (mantık + widget; küçük ekran ve büyük yazıda taşma kontrolü dahil).
- Ekran turu ve uçtan uca akışlar: `flutter drive --driver=test_driver/integration_test.dart --target=integration_test/tour_test.dart -d <cihaz> --dart-define=TOUR_DIR=/mutlak/klasör`.
