# Nayt1: Knight Online Genie yardımcı uygulaması

Bu dosya **amacı, davranışı ve durumu** anlatır. Çalışma kuralları [CLAUDE.md](CLAUDE.md) içinde, her parçanın iç mantığı kendi klasöründeki `CLAUDE.md` dosyasındadır.

## Amaç ve sınırlar
Farm işini **Genie** yapar. Nayt1, Genie'nin yapamadığı işleri ekrana bakıp tuş ve tıklama göndererek tamamlar.
Kullanıcı, bunun oyun kurallarına aykırı olduğunu ve ban riskini biliyor.

Değişmez sınırlar:
- Oyunla tek temas: ekran görüntüsü okumak ve standart Windows girdisi (`SendInput`) göndermek.
- Oyun belleği okunmaz, DLL/exe enjekte edilmez, oyun dosyası ve paket değiştirilmez.
- Anti-cheat'ten gizlenme, onu atlatma veya tespit edilmemek için girdiyi insana benzetme kodu yazılmaz.
- Oyun `SendInput` girdisini kabul etmiyorsa etrafından dolaşılmaz; durum kullanıcıya bildirilir.

## Teknik temel
- WinForms, .NET Framework 4.8. Dış kütüphane yok.
- Ekran yakalama: `Graphics.CopyFromScreen`. Oyun görünür ve önde olmalı.
- Tanıma: kendi şablon eşleştirmemiz ve renk ölçümü (`Screen` klasörü).
- Ayarlar: exe'nin yanında `profile.json`.

## Yapı
Her klasör bir konu, her dosya bir sınıf. Klasör listesi ve bağımlılık yönü [CLAUDE.md](CLAUDE.md) içindedir.

## Ortak davranış
- **Sesli uyarı yok.** Durum ve hatalar pencerede ve log dosyasında görünür. Onay kutusu yalnız ölüm döngüsü başlarken, hata kutusu yalnız profil dosyasında çıkar.
- **Otomatik işlerin hepsi kapalı gelir,** kullanıcı açar.
- **Durdurma:** üstteki Durdur ve **Ctrl+Shift+Q** her şeyi keser ve bağlantıyı düşürür. Her sekmenin kendi durdurma düğmesi de vardır.
- **Oyun arkada kalırsa** aktarım, kurtarma ve ölüm döngüsü bekler, öne gelince ekrana yeniden bakıp sürer. Basılı tuş bırakılır.
- Oyun öndeki pencere değilse girdi gönderilmez.
- Her adımdan sonra beklenen ekran doğrulanır. Doğrulanamazsa tahminle tıklanmaz.

## Görevler
### Eşya listesi
1. Kullanıcı **Çantayı tara**'ya basar; çantadaki dolu yuvalar listelenir. Liste her açılışta boştur, her taramada baştan kurulur.
2. Her dolu yuva ayrı satırdır: aynı simgeli iki eşya farklı olabilir.
3. Her eşya için seçim: **Üstümde kalsın**, **VIP'e Aktar**, **Sadece Magic Bag'e al**, **Çöpe at**.
4. **Üstte kalacak adet:** yığının o kadarı çantada kalır, fazlası VIP'e gider.

Listede olmayan eşya üstte kalır; "Listede olmayan eşyaları da taşı" açıksa taşınır. Aynı simgeyi kullanan eşyalar (örneğin farklı + seviyeleri) aktarımda ayırt edilmez.

### Aktarım (VIP ve Magic Bag)
Tetikleme:
- **Elle:** **Şimdi aktar**.
- **Otomatik:** çanta göstergesi 4 sn kesintisiz doluysa. Doluluk için envanter açılmaz.

Adımlar: envanteri aç → çöp → VIP (sağ tık) → kalan Magic Bag'lere (sürükleme, takılı olanlar sırayla) → kapat. VIP açılmazsa (key yok) doğrudan Magic Bag'e geçilir.

Aynı doluluk için iş, gösterge sönene ya da 10 dakika geçene kadar yeniden başlamaz.

**Genie:** istenirse aktarım süresince Attack kapatılır, istenen noktaya yürünür, bitince Attack açılır. Genie durdurulmaz (yeniden başlatması ~65 sn sürer).

### Çöpe atma
Yalnız "Çöpe at" seçilen eşyalar, oyundaki çöp kutusu ve onay penceresiyle yok edilir. **Geri alınamaz;** aynı simgeli bütün yığınlar gider.
- **Şimdi aktar** ve çanta dolunca: hepsi atılır.
- "Çanta/ağırlık dolunca otomatik çöpe at" açıksa: 2 dakikada bir envanter açılıp ağırlığa bakılır, boş ağırlık 25 ya da altına inince atılır.

### Town
İstenirse çanta, takılı Magic Bag'ler ve VIP'in hepsi doluyken Town atılır ve çalışan Genie durdurulur.

### Çanta göstergesi (1920x1080 kaydından)
- Ekranın sağında yarı saydam kırmızı çanta. Dolmaya yaklaşınca ~1 sn'de bir yanıp söner, tam doluyken sürekli parlaktır.
- Opaklık arka plana göre ölçülür (200 ms arayla). Dolu 0,56-0,66; sönük faz 0,37 altı. Eşik 0,45, süre 4 sn.

### Silah tamiri (Magic Hammer)
- Sağ ya da sol eldeki silah göstergesi 4 sn kesintisiz kırmızıysa, seçilen skill sayfası ve tuşuna basılır. Hangi el önce kırılırsa o tetikler.
- Yanıp sönerken basılmaz; gösterge sönmeden aynı el için yeniden denenmez.
- Elbise kırılması izlenmez.

### Skill / Pot
Her satır bir tuştur: süre dolunca ya da HP/MP yüzdesi eşiğin altına inince basılır. Pot ve heal yalnız buradan basılır.

### Takılma kurtarma
Genie çalışırken konum ve EXP seçilen süre (varsayılan 30 sn) boyunca değişmezse: Attack kapanır, karakter açık bir yöne yürütülür, Attack açılır.

### Ölüm döngüsü (EXP düşürme)
Başlangıç şartı: doğma noktası Raon Camp, yakında Burning Skeleton'lar; Genie ve otomatik pot kapalı.
- Kullanıcı hedef seviye ve yüzdeyi girer, ölüm başına kaybı seçer: premium yok %5, premium %2,5, EXP premium %1.
- **Hesapla** ekrandan okur ve ölüm sayısını gösterir. Elle girilen seviye önceliklidir.
- **Nokta girildiyse** doğunca önce oraya yürünür, canavar orada aranır. **Nokta 0 ise** yürünmez, doğulan yerde beklenir.
- Z ile hedef seçilir; önce Burning Skeleton, yoksa Skeleton Champion. Hedefin adı doğrulanmadan R'ye basılmaz.
- **Hedefin altına inilmez.** Bir ölüm daha altına düşürecekse durur ve Confirm'e basmaz, karakter yerde kalır.
- Ayrıca durur: EXP okunamazsa ya da değişmezse, kayıp beklenenden çoksa, 60 aramada canavar bulunamazsa, hedef seçildikten sonra 300 sn ölünmezse, ölüm sınırına gelinirse.
- İstenirse yürürken sıkışınca Gate skilli atılır.

## Çözünürlük
Arayüz çözünürlükle büyümez, kenarlara tutunur; ölçekli arayüz de denenir. Asıl denenen 1920x1080'dir. Testlerde 1920x1200 kareleri de var. 1366x768 yalnız kayıttan üretilmiş görüntülerle sınandı.

## Oyun tuşları
Skill sayfası F1-F8, skill yuvası 1-0, envanter I, en yakın hedef Z, saldırı ve hedefe koşma R, yürüme WASD (ilk adım yere tıklama).

## Durum
Oyunda denendi:
- VIP ve Magic Bag aktarımı, çöpe atma, Genie Attack kapat/aç, Town, oyun arkada kalınca bekleme.
- Takılma kurtarma.
- Ölüm döngüsü: 77 ölüm, 77 yürüyüşün hepsi noktaya vardı.

Oyunda **denenmedi:**
- `Storage` klasörünün parçalara ayrılmış hâli (26 Aralık 2026). Derlenmiş kod eskisiyle karşılaştırıldı, mantık aynı.
- Sıkışınca Gate atma (yalnız simülasyon).
- Nokta 0 iken doğulan yerde bekleme.
- Sol el kırık silah (yalnız yapay kare).

## Test verisi
`Nayt1/tests/fixtures/`: oyundan alınmış PNG kareler. Nasıl çalıştırılacağı [tests](Nayt1/tests/CLAUDE.md) içindedir.
