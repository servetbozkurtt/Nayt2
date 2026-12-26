# Screen: ekrandan okuma

Bir kareyi (`Bitmap`) alır, anlamını döndürür. **Oyuna tuş ya da tıklama göndermez.**

| Dosya | Ne okur |
|---|---|
| `Finder` | Şablon resmini karede arar; ölçekleri dener |
| `WindowFinder` | Pencere arar ve son yerini hatırlar (hızlı) |
| `Match` | Bulunan yer ve arayüz ölçeği |
| `Layout` | Envanter/VIP/Magic Bag noktaları, pencere başlığına göre |
| `UiSpace` | Kenara/köşeye tutunan öğelerin yeri (HP, EXP, hedef adı) |
| `Hud` | Seviye, konum, EXP, HP/MP, hedef adı ve canı |
| `Digits` | Oyunun rakam yazısı |
| `Vision` | Eşya simgesi karşılaştırma, boş yuva, çanta opaklığı, silah kırmızılığı |
| `Indicator` | Sağ kenardaki yarı saydam çanta ve şövalye göstergesi |
| `FullBagDetector` | "Yeterince uzun süre kesintisiz mi" (çanta ve kırık silah) |
| `ResolutionContext` | Kare boyutu oranı; taban 1920x1080 |

## Koordinat mantığı
Knight Online arayüzü çözünürlükle **büyümez**: öğeler aynı piksel boyutunda kalır, bir kenara ya da köşeye tutunur. Bu yüzden:
- Sayılar 1920x1080 kaydına göre yazılır, sonra çevrilir: pencere içi noktalar `Layout.Map`, kenara tutunanlar `UiSpace`.
- **Koordinatı ekran boyutuna orantılama.** 1920x1200'de yanlış yere düşer.
- Ölçek, bulunan pencereden gelir (`Match.Scale`, `UiSpace.Detected`).

## Ezme
- **Emin değilse `null`.** Yanlış okumak, okumamaktan kötüdür. Maliyet/fark eşiklerini "daha çok okusun" diye gevşetme.
- **Eşikler ölçülmüştür.** Değiştirmeden önce testteki bütün karelere bak:
  - `SameItem` < 16: aynı eşya en çok 13,5; farklı eşya en az 18.
  - `BrokenRedness` 30: kırık silah 100-130, küçük ekranda 37'ye iner.
  - Çanta opaklığı 0,45 (`Profile.BagOpacity`): dolu 0,56-0,66; sönük faz 0,37 altı.
- **Yanıp sönme dolu/kırık sayılmaz.** Gösterge 4 sn (`BagSeconds`) kesintisiz parlak olmalı.
- **Rakam şablonları kademelidir,** oyunun kayıpsız karelerinden alındı. Elle çizilmiş ya da siyah-beyaz şablon 5/6'yı karıştırır.
- **Bütün ekranı aramak saniyeler sürer.** Önce bilinen yer, sonra dar bölge, en son geniş arama.
- **Hedef adı renge göre okunmaz:** renk canavarın seviyesine göre değişir. Parlaklık ve kontur kullanılır.
- **JPEG kareden şablon ya da eşik çıkarma:** sıkıştırma pikselleri bozar. PNG kullan.
- **Şablon adı = `Templates` içindeki dosya adı.**

## Bilinen sınır
Sol el (`LeftWeaponRedness`) gerçek kırık sol el karesiyle doğrulanmadı, yapay kareyle sınandı.
