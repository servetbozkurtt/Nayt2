# UI: pencere ve sekmeler

Tek pencere (`Form1`). Oyuna kendisi iş yaptırmaz: ayarı alır, görevi başlatır, sonucu gösterir.

## Sekmeler
| Sekme | Nerede | Ne yapar |
|---|---|---|
| VIP KEY | `Form1.Items.cs`, `Form1.Options.cs` | Eşya listesi, aktarım, otomatik işler, Genie ayarları |
| ÖLÜM | `Form1.Death.cs` | Seviye/hedef, hesap, ölüm döngüsünü başlatma |
| Skill / Pot | `SkillPage.cs` | Süreyle ya da HP/MP eşiğiyle tuş basma. Silah tamiri kartı da burada görünür |
| Kayıt | `CapturePage.cs` | Oyunu 30 kare/sn kaydeder (`captures\`), F9 durdurur |

## Form1 parçaları
Hepsi aynı sınıftır (`partial`); alanlar ortaktır.
- `Form1.cs`: alanlar, kurucu, simge alanı, kapanış, genel kısayol (Ctrl+Shift+Q = genel durdur).
- `Form1.Tasks.cs`: bağlanma, `Start`, `Stop`, `StopTab`, aktarım (`Transfer`) ve kurtarma (`Rescue`).
- `Form1.Monitor.cs`: `Watch`, 200 ms'de bir oyuna bakar ve otomatik işleri tetikler.
- `Form1.Layout.cs`: **yerleşim yalnız burada**. `Form1.Designer.cs` kontrolleri yalnız oluşturur.
- `Form1.ProfileFiles.cs`: profil yedekleme/yükleme. `Form1.Log.cs`: günlük.
- `Theme.cs`: renk, boşluk ve kart düzeni. `FlatTabs.cs`: sekme şeridi.

## Mantık
- **Aynı anda tek görev.** Her iş `Start` ile açılır; `running` doluysa yenisi başlamaz.
- **İzleme görev çalışırken durur** ve yalnız oyun öndeyken bakar.
- **Otomatik işlerin sırası** (`Watch`): hammer; sonra çanta doluysa aktarım, yoksa çöpe atma, yoksa Town kontrolü; sonra aralıklı ağırlık kontrolü; en son takılma kurtarma.
- **Çanta dolu** işi, gösterge sönene ya da `RetryMinutes` geçene kadar yeniden başlamaz (`handled`).

## Ezme
- **Seçenek kutuları işaretli gelmez.** Varsayılanlar `Profile` içinde kapalıdır.
- **Eşya listesi her açılışta boş başlar,** her taramada baştan kurulur. Aynı simgeli iki yuva iki ayrı satırdır (aynı simgeli iki silah farklı olabilir).
- **"Ne olsun" metinleri** yalnız `ItemChoice` içinde yazılır.
- **Elle girilen seviye** ekrandan okunanla ezilmez (`levelFromUser`). Kodla atarken `SetLevel` kullan.
- **İki el ayrı izlenir** (`brokenHands`, `hammered`): hangisi önce kırılırsa hammer'a o bastırır. Hammer görev açmaz, kullanıcı oynarken de basar.
- **Genel Durdur** bağlantıyı da keser (`connected`). **Sekme durdur** yalnız kendi sekmesinin işini keser. Yeni otomatik iş eklersen ikisine de ekle.
- **Koddan kurulan ayarlar** `showProfile` zincirine eklenmeli; yoksa "Profil yükle" sonrası ekranda eski değer kalır.
- **Arayüz kontrolü görev iş parçacığında okunmaz.** Değerler `Start` öncesi alınır, sonuç `BeginInvoke` ile yazılır.
- **`Rescue` içindeki `new Profile()` bilerek boştur:** kurtarma sırasında aktarım noktasına yürünmesin.
- **Koordinat 0,0 "yürüme" demektir.** "Sıfırla" düğmesi bunu yapar.
- **Ölçüler `Theme.S` ile verilir** (Windows ekran ölçeği).
- **Kayıt çok yer kaplar** (dakikalar içinde GB). Kendiliğinden başlatma.

## Bilinen eksik
`SkillPage` profili kurulurken alır. "Profil yükle" sonrası Skill sekmesi eski profile bağlı kalır: yüklenen skill ayarları program yeniden açılınca görünür, o ana kadar sekmede yapılan değişiklik kaydedilmez.
