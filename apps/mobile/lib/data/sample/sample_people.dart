/// Fictional members and review texts for the prototype. Not real people.
class SampleMember {
  const SampleMember(this.id, this.name, this.followers, this.following, this.genres, this.movieShare, this.era);
  final String id;
  final String name;
  final int followers;
  final int following;
  final List<String> genres;
  final double movieShare;
  final String? era;
}

const sampleMembers = [
  SampleMember('u-ece', 'Ece Demir', 42, 18, ['Dram', 'Romantik', 'Müzik'], 0.8, '2010’lar'),
  SampleMember('u-mert', 'Mert Yıldız', 17, 25, ['Bilim Kurgu', 'Gerilim', 'Aksiyon'], 0.65, '2020 sonrası'),
  SampleMember('u-zeynep', 'Zeynep Aksoy', 63, 12, ['Gizem', 'Suç', 'Dram'], 0.55, '2010’lar'),
  SampleMember('u-can', 'Can Özkan', 8, 30, ['Komedi', 'Macera'], 0.9, '2000’ler'),
  SampleMember('u-selin', 'Selin Arslan', 29, 9, ['Dram', 'Tarih', 'Savaş'], 0.7, '2020 sonrası'),
  SampleMember('u-burak', 'Burak Şahin', 51, 40, ['Gerilim', 'Suç', 'Gizem'], 0.4, '1990’lar'),
  SampleMember('u-elif', 'Elif Koç', 12, 6, ['Romantik', 'Komedi'], 0.85, null),
  SampleMember('u-emre', 'Emre Kılıç', 4, 3, [], 0.5, null),
  SampleMember('u-ayse', 'Ayşe Tunç', 36, 21, ['Bilim Kurgu', 'Dram'], 0.6, '2010’lar'),
  SampleMember('u-onur', 'Onur Çelik', 19, 14, ['Aksiyon', 'Savaş', 'Tarih'], 0.75, '2020 sonrası'),
];

/// (text, containsSpoilers)
const sampleReviewTexts = [
  ('Görüntü yönetimi tek kelimeyle büyüleyici. İkinci izleyişte detayları fark ettikçe daha çok sevdim.', false),
  ('Temposu yer yer düşse de son yarım saat her şeye değiyor. Müzikler hâlâ aklımda.', false),
  ('Oyunculuklar çok güçlü ama senaryo bana biraz uzun geldi. Yine de izlenmeli.', false),
  ('Final sahnesinde karakterin aslında baştan beri neyi sakladığını öğrendiğimizde ağzım açık kaldı.', true),
  ('Sessiz anlarına bayıldım; acele etmeyen, insana nefes aldıran bir yapım.', false),
  ('Beklentim yüksekti, karşıladı. Arkadaşlarla izleyip uzun uzun konuştuk.', false),
  ('Bir yerden sonra tahmin edilebilir oluyor ama atmosferi her şeyi telafi ediyor.', false),
  ('Ana karakterin son kararı hikâyenin bütün anlamını değiştiriyor; ikinci yarıdaki o kayıp sahnesi çok ağırdı.', true),
];
