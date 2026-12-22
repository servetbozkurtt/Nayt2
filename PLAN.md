# Nayt1: Knight Online Genie yardımcı uygulaması

## Amaç ve sınırlar
Farm işini **Genie** yapar. Nayt1, Genie'nin yapamadığı işleri ekrana bakıp tuş ve tıklama göndererek tamamlar.
Kullanıcı, bunun oyun kurallarına aykırı olduğunu ve ban riskini biliyor.

Agentlar için değişmez kurallar:
- Oyunla tek temas: ekran görüntüsü okumak ve standart Windows girdisi (`SendInput`) göndermek.
- Oyun belleği okunmaz, DLL/exe enjekte edilmez, oyun dosyası ve paket değiştirilmez.
- Anti-cheat'ten gizlenme, onu atlatma veya tespit edilmemek için girdiyi insana benzetme kodu yazılmaz.
- Oyun `SendInput` girdisini kabul etmiyorsa etrafından dolaşılmaz; durum kullanıcıya bildirilir.

## Teknik temel
- Mevcut WinForms projesi (`Nayt1/Nayt1.csproj`), .NET Framework 4.6.1'den 4.8'e yükseltilir.
- Ekran yakalama: `Graphics.CopyFromScreen`. Oyun pencere modunda ve görünür olmalı.
- Tanıma: piksel/renk oranı ve OpenCvSharp şablon eşleştirme.
- Ayarlar: JSON profil (bölge koordinatları, eşikler, eşya listesi, sınırlar).

## Yapı
| Parça | Görev |
|---|---|
| `Capture` | Oyun penceresini bulur, kare alır |
| `Detectors` | Çanta/dayanıklılık göstergeleri, yuva içerikleri, ölüm penceresi, exp yüzdesi |
| `Input` | Tuş ve tıklama gönderir; yalnızca oyun penceresi öndeyse |
| `Tasks` | `StoreItems`, `MagicHammer`, `DeathLoop`; her biri adım adım durum makinesi |
| `Runner` | Aynı anda tek görev çalıştırır, diğerini sıraya alır, iptal eder, loglar |
| `MainForm` | Görev seçimi, Başlat/Duraklat/Durdur, canlı durum, ayarlar |

## Ortak davranış
- **Sesli uyarı ve açılır bildirim yok.** Durum ve hatalar yalnızca formda ve log dosyasında görünür.
- Genie mümkün olduğunca açık kalır; hiçbir görev onu tekrar tekrar durdurup başlatmaz (her durdurmadan sonra 1 dakika bekleme var). Ölüm döngüsü başlamadan bir kez kapatılır.
- Global acil durdurma kısayolu; basılı tuş varsa bırakılır.
- Kullanıcı mouse veya klavyeye dokunursa görev duraklar.
- Her adımdan sonra beklenen ekran doğrulanır. Doğrulanamazsa görev durur; tahminle tıklamaz.
- Oyun penceresi öndeki pencere değilse girdi gönderilmez.

## Görevler
### Eşya seçim ekranı
1. Kullanıcı "Çantayı tara"ya basar; Nayt1 açık inventory'deki dolu yuvaları keser.
2. Formda her eşya simgesiyle listelenir (aynı simgeler tek satır). İsim, kullanıcının isteğe bağlı yazdığı etikettir.
3. Kullanıcı her eşya için **Üstümde kalsın** veya **Depola** seçer.
4. Seçimler profile simge görüntüsüyle kaydedilir ve sonradan değiştirilebilir.

Seçilmemiş veya yeni görülen eşya **üstte kalır**, listede "yeni" olarak işaretlenir. Simge karşılaştırmasında adet yazısı yok sayılır. Simge emin eşleşmezse eşya taşınmaz. Aynı simgeyi kullanan eşyalar (örneğin farklı + seviyeleri) ayırt edilmez; ekranda bu belirtilir.

### Depolama (VIP çanta ve Magic Bag)
Formda **VIP KEY** sekmesi: eşya seçim listesi, **Şimdi aktar** butonu, otomatik aktarımı aç/kapat.

Tetikleme:
- **Otomatik:** yalnızca inventory tamamen dolunca (aşağıdaki "Çanta göstergesi"). Doluluk için inventory açılmaz.
- **Manuel:** **Şimdi aktar** butonu, doluluk beklemeden aynı adımları çalıştırır.

Adımlar:
1. Inventory'yi aç.
2. Karakter görselinin sol altındaki sandık simgesine tıkla ("VIP Storage"), VIP çantayı aç.
3. **Depola** seçili eşyaları sağ tıkla hızlıca aktar (olmazsa sürükle); her aktarımı doğrula.
4. VIP dolduysa veya yoksa kalan seçili eşyaları **Magic Bag**'lere taşı. Takılı Magic Bag sayısı (0-3) ekrandan okunur; her birinin sekmesi (Bag1-Bag3) sırayla doldurulur. Taşıma yöntemi (sürükle) kuru çalışmada doğrulanır.
5. Açılan pencereleri kapat.

Her yer doluysa uyarı verilmez; log yazılır ve gösterge bir kez sönüp yeniden tam dolu olana (veya butona basılana) kadar tekrar denenmez. Genie durdurulmaz. Eşya satma, silme veya yere atma yapılmaz.

#### Çanta göstergesi (videodan gözlem, 1920x1080)
- Ekranın sağında yaklaşık x=1830-1920, y=645-730 bölgesinde yarı saydam kırmızı çanta simgesi.
- Dolmaya yaklaşınca ~1 sn periyotla yanıp söner (bazen tamamen kaybolur, bazen soluk kalır). Tam doluyken sürekli parlak.
- Detector simgenin opaklığını arka plana göre ölçer (200 ms aralıkla). Ölçülen: dolu 0,56-0,66; sönük faz 0,37 altı. Eşik 0,45, süre 4 sn.

### Magic Hammer (tamir)
- Tetikleme: silah göstergesindeki (sağ altta şövalye figürü) kılıç 4 sn kesintisiz kırmızıysa. Yanıp sönerken çalışmaz.
- Seçilen skill sayfası tuşuna (varsayılan F1), sonra rakam tuşuna (varsayılan 7) basılır. Yuvada hammer yoksa bir şey olmaz; gösterge sönmeden tekrar denenmez.
- Genie Hammer ayarına karışılmaz, Genie durdurulmaz.
### Ölüm döngüsü (exp düşürme)
Başlangıç şartı: doğma noktası Raon Camp, yakında Burning Skeleton'lar; Genie ve otomatik pot kapalı.

- Kullanıcı hedef seviyeyi (1-83) ve EXP yüzdesini girer; ölüm başına kaybı seçer: premium yok %5, premium (DC vb.) %2,5, exp premium %1.
- **Hesapla** ekrandan seviye ve EXP'yi okur, yaklaşık ölüm sayısını gösterir. Seviye okunamazsa kullanıcının girdiği kullanılır.
- Döngü: Z, R; ölüm penceresi; EXP oku; Confirm; 4 sn yüklenme; tekrar.
- Durur: hedefe ulaşınca; EXP okunamazsa veya değişmezse; kayıp beklenenden yüksekse; 60 sn'de ölünmezse; ölüm sınırında (tahmin + pay); kullanıcı fare/klavyeye dokunursa.
- R'den önce hedef doğrulanır: etiket + yeşil üçgen. Önce Burning Skeleton; bulunamazsa Skeleton Champion. İkisi de yoksa saldırılmaz, döngü durur. Etiket görünmüyorsa D ile dönülüp yeniden denenir.

## Fazlar
1. **İskelet ve girdi denemesi:** pencere bulma, önizleme, Başlat/Durdur, acil kısayol, oyunda tek tuşluk deneme.
   - Kabul: oyun girdiyi alıyor; Durdur 1 saniye içinde etkili. Alınmıyorsa proje burada durur.
2. **Kalibrasyon ve detector'lar:** bölge seçimi, profil, ekran görüntüsü ve video testleri.
3. **Eşya seçim ekranı ve depolama:** önce tarama ve seçim listesi, sonra "kuru çalışma" (tıklamadan ne yapacağını loglar), sonra gerçek aktarım.
   - Kabul: seçili olmayan hiçbir eşya taşınmaz; yanıp sönerken otomatik aktarım başlamaz.
4. **Magic Hammer:** gösterge detector'ı ve tamir görevi.
   - Kabul: kırık yokken hiç çalışmaz; bir tetiklemede tek hammer kullanılır.
5. **DeathLoop:** önce tek tur, sonra döngü.
   - Kabul: hedef exp veya ölüm sınırında durur.

## Çözünürlük
Yalnızca tam ekran. Pencereler başlıklarından, göstergeler şekillerinden aranır; arayüzün aynı boyutta kalması veya ekranla küçülmesi desteklenir. 1366x768 yalnızca kayıttan üretilmiş görüntülerle sınandı, gerçek cihazda denenmedi.

## Oyun tuşları
Skill sayfası F1-F8, skill yuvası 1-0, inventory I, minimap N, en yakın hedef Z, temel saldırı ve hedefe koşma R, yürüme WASD, skill penceresi K, karakter penceresi U.
Ölüm döngüsünde yürüme Z + R ile yapılır.

## Durum
- Depolama, Magic Hammer ve ölüm döngüsü kodlandı; detector testleri (`Nayt1/tests/detectors.ps1`) geçiyor. **Oyunda henüz denenmedi.**

## Test verisi
`Nayt1/tests/fixtures/`: `1.mp4` (inventory, VIP, çanta göstergesi), `2.mp4` (silah göstergesi), `3.jpeg` (kırık silah), `4.mp4` (ölüm döngüsü), test kareleri.
