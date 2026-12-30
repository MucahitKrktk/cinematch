# CineMatch mobil — tasarım notları

Kaynaklar: `docs/DESIGN_SYSTEM.md`, `apps/web/src/shared/styles/index.css` ve 2 Kasım 2026'da 390 px ve 1440 px genişlikte
çalıştırılıp incelenen web (izole üretim stack'i). Yeni bir kimlik yok: webin dili dokunmatik ekrana uyarlanıyor.

## Webden taşınan kurallar
- **Her ekran, içindeki filmin ışığıyla aydınlanır.** Sahne ekranı doldurur ya da bulanık renkleri sayfanın arkasına yayılır
  (`Ambient`). Arayüzün kendisi neredeyse renksizdir: koyu temada tuval `#0a0b0d`, yazı `#f5f5f7`; açık temada `#f5f5f7` ve `#1c1c1e`.
- **Tek dolu düğme:** `solid` (koyu temada beyaz, açık temada koyu). Diğerleri cam ya da düz yazı. Yıldız `#f4b740` yalnızca verilen puanda.
- **Afiş üstündeki metin** her zaman `media-scrim #08090b` geçişi üstünde ve beyazdır.
- **Tipografi:** Apple cihazlarda sistem yazısı (SF Pro), Android'de Inter. Sıralamayı boyut ve kalınlık kurar: ekran başına tek
  büyük başlık (43–58), 700; büyük harfli etiket ve geniş harf aralığı yok. Puan `8.5`, süre `2s 49dk`, ayırıcı ` · `.
- **Kutular:** sayfanın üstündeki kart, çip, alan ve yükleniyor kutuları yarı saydamdır (`panel`, seçili parça `panelOn`); filmin ışığını geçirir.
  Düz `surface` yalnızca görsellerin arkasında ve kendi zemini olan pencerelerde kullanılır.
- **Kare hizası:** dik ekranda yatay karenin yalnızca dörtte biri görünür; `Still` konuyu ortaya alır. Önce cihazın kendi yüz algılaması
  (iOS Vision, Android `FaceDetector`), yüz yoksa ayrıntının yoğun olduğu bölge, belirgin değilse orta (`core/still_focus.dart`).
- **Biçim:** sahne kartı 22, cüzdan kartı 32, kaydırma kartı 34 px yarıçap; düğme/çip/arama tamamen yuvarlak. Kartların kenarı ince iç ışık.
- **Hareket:** yavaş başlayıp yumuşak biten, kısa; zıplama yok. 90 / 160 / 240 / 420 ms; basınca 0.98 ölçek.
  Azaltılmış hareket tercihinde süreler sıfıra iner.

## Mobile uyarlama
- Kenar boşluğu 20 px, bölümler arası 40 px, başlık→içerik 16 px, kartlar arası 14 px (web mobil ölçüleri).
- **Yüzen alt gezinme:** cam kapsülde dört sekme (Ana Sayfa, Kaydır, Filmlerim, Profil), yanında yuvarlak Keşfet/arama düğmesi.
  288×62 px, yarıçap 31. Seçili sekme renk değil, ikinci bir saydam cam parçasıdır. Trendler ve "Bu akşam" Ana Sayfa'dan,
  kendi listelerin Listem'den, Takip/Ayarlar Profil'den açılır. Film sayfasında çubuğun yerine "Listeme ekle" gelir.
  Alt güvenli alan hesaba katılır (kabuk `MediaQuery.padding.bottom` değerine çubuğun yüksekliğini ekler). Klavye açıkken ve
  tam ekran akışlarda çubuk gizlenir.
- **Tek el:** ana eylemler alt yarıda; Kaydır'da düğme yok, kart her yerinden sürüklenir; "Bu akşam" seçenekleri ekranın alt yarısında.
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
  başlık kalır. Sheet'lerde kapat düğmesi iki platformda da sağdadır ve başlığın ilk satırıyla aynı hizada durur: başlık, metin
  ve düğmeler tek bir sol kenarı paylaşır.

## Hesapsız kullanım
Karşılama ekranındaki "Hesapsız göz at" uygulamayı misafir olarak açar (cihazda hatırlanır; çıkış yapınca karşılama ekranına dönülür). Ana Sayfa, Keşfet, arama, trendler, detay, kişi ve "Bu akşam" açıktır. Kaydır, Filmlerim ve Profil sekmeleri yerinde kalır ama ne işe yaradıklarını anlatan bir kapı gösterir (`GuestGate`). Kaydetme, puan, yorum, liste ve takip gibi işlemler ekranda bir giriş sayfası açar (`showSignInSheet`); hiçbir şey değişmiş gibi görünmez. Misafire eşleşme yüzdesi gösterilmez; Ana Sayfa'da ilk sıranın adı "Çok sevilenler" olur ve tek bir davet kartı çıkar.

## Ekranlar
| Akış | Ekran |
|---|---|
| Giriş | Karşılama (afiş bandı + "İyi filmler / *doğru insanları bulur.*"), Giriş, Kayıt, Şifremi unuttum, Yeni şifre |
| Onboarding | 1) izlediklerini seç (2:3 afiş ızgarası) 2) nasıl buldun (beğendim / beğenmedim) → "Film zevkini *tanımaya başladık.*" |
| Ana Sayfa | "Bugün öne çıkanlar" (günün en çok izlenen 6 film ve dizisi; elle kaydırılır, noktalar yerini gösterir), "Listeme ekle" / "Nerede izlenir?", sahne kartları, üyeye "Bu akşam senin filmin/dizin" kartı (önce Listem, sonra Bana göre dediklerin, sonra öneriler; karıştırılır), ruh hali çipleri, Bu hafta yükselenler, Keşfet karoları |
| Bu akşam | ruh hali → tür → süre (1 / 3 ilerleme), karar sahnesi, "Neden bu?", Başka bir şey seç, alternatifler |
| Keşfet | "Canın ne çekiyor?": beş duygu şeridi, kısayollar, Tüm katalog. Parametreyle: katalog (tür, filtre alt sayfası, çipler, 2 sütun afiş); Arama (yapımlar + kişiler, son aramalar); Trendler |
| Kaydır | Karışık/Film/Dizi, kart yığını (düğme yok; sürükledikçe kart sağda yeşile, solda kırmızıya, yukarıda maviye boyanır, üstündeki eğik damga büyür ve bırakınca sayılacağı anda beyaza döner; jestsiz yol "…" menüsü ve VoiceOver/TalkBack eylemleri), → Bana göre, ↑ Sonra izle, ← Bana göre değil, köşede "Zaten izledim" ve ardından "Sevdin mi?"; sonuç satırı, geri al, oturum sonucu; ilk 10 kararda "Seni tanımaya başladım" özeti |
| Detay | sahne, altta "Listeme ekle", "Kütüphaneme ekle", izlendiyse kalp, fragman, "…" (Bana göre, Bana göre değil, Bir listeme koy), büyük eşleşme yüzdesi, Özet, Oyuncular ve ekip, Detaylar, Nerede izlenir?, İzleyenler ne düşünüyor? (puan + yorumlar), Sana benzer |
| Kişi | portre, roller, ad, doğum/yaş · doğum yeri, biyografi (devamını oku), Yapımları ızgarası; oyuncu kartları ve kişi araması buraya açılır (`/<sekme>/p/:id`) |
| Bildirimler | Ana Sayfa'daki zil (sayaç) → başlık, satırlar (avatar, tek cümle, zaman, "Yeni"); açılınca okundu sayılır (`/<sekme>/notifications`). Takip ekranında "Son paylaşımlar": takip edilenlerin yorumları |
| Filmlerim | Listem (izleyeceklerin; kendi listelerin klasör olarak üstte) / Kütüphanem (izlediklerin; "Sevdiklerim" süzgeci); cüzdan gibi üst üste kartlar + geri al; liste detayı ve düzenleme |
| Profil | tür küreleri, ad, tek cümle, sayılar, Zevkini oluşturanlar (`/profile/taste`, tek tek çıkarılabilir), Yorumlarım, Takip ettiklerin, üye profili, Ayarlar, Gizlilik, Koşullar |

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

**Açılış animasyonu** (`lib/app/launch.dart`, `launch_scene.dart`): yerel açılış ekranındaki işaretin tam üstünden başlar. İşaret bir
projektördür: lamba titreyip yanar, halka bir tur döner, boşluktan kaçan ışık karanlık duvardaki afişleri tarar, "CineMatch" yazısı ışık
geçerken yanar; tur bitince duvarın tamamı aydınlanır ve mercek açılıp uygulamayı gösterir (yaklaşık 2,4 sn, hafif titreşim). Afişler
kodla çizilen uydurma filmlerdir: ağ ve telif gerektirmez. Uygulama hazır değilse halka dönmeye devam eder; dokununca atlanır; derin
bağlantı ve Hareketi Azalt kısa bir geçişle açılır.

Tam hâli günün ilk açılışında oynar; aynı gün sonraki açılışlar dönüşü atlar ve bir saniyeden kısa sürer. İndirilen görseller
cihazda saklanır (`core/artwork_store.dart`, en çok 200 MB), sonraki açılışta yeniden indirilmez.

Kaydır sekmesinin simgesi iki platformda da kendi çizimimizdir (`CineIcons.ttf`, üreten: `tool/make_icon_font.py`).

## Fontlar
Inter (SIL Open Font License 1.1), Google Fonts'tan statik TTF olarak `assets/fonts/` altında; yalnızca Android'de görünür. Apple cihazlarda sistem yazısı kullanılır, uygulamayla dağıtılmaz.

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
