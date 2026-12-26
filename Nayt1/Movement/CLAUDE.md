# Movement: yürüme ve takılma

Karakteri haritadaki bir noktaya götürür. **Yürüyen tek sınıf `Walker`'dır;** ikinci bir yürüme kodu yazma.

- `Walker`: `WalkTo` (noktaya git), `Escape` (sıkışmadan çık), `Position`.
- `Obstacles`: çarpılan yerlerin haritası ve çevresinden yol bulma.
- `StuckDetector`: Genie çalışırken karakter takıldı mı (konum **ve** EXP değişmiyor).
- `Town`: Town düğmesi; gidildiği konumun sıçramasından anlaşılır.

## Mantık
- **Bakılan yön ekranda yazmaz.** Yürünen yoldan, konum yazısının değişiminden ölçülür.
- **İlk hareket fareyledir** (`MouseMove`): yere tıklanınca karakter kendisi döner, yönü bilmek gerekmez. Kapı dibinden çıkışı bu sağlar. 7 birimden yakın hedefte kullanılmaz, tıklama hedefi aşar.
- **Sonra W basılı,** A/D ile düzeltilir. Dönüş hızı yürürken öğrenilir.
- **Engel yalnız çarpınca öğrenilir** ve program açık kaldıkça hatırlanır (`Known`, ortak).
- **Sıkışınca sıra:** fare → `Teleport` (ölüm döngüsünde Gate) → `Escape` ile bütün yönler. Sonra o anki konumdan yeni yol.

## Ezme
- **Haritada x doğu, y kuzeydir.** D tuşu saat yönüne döndürür, bu yüzden `learnedTurnRate` eksidir. İşareti çevirme.
- **Tuş `finally` içinde bırakılır.** Yoksa karakter sonsuza dek yürür.
- **Sıkışınca öğrenilen engeller geri alınır** (`Obstacles.Save`): yön yanlış sanılırken öğrenilmişlerdir ve doğru yolu kapatırlar.
- **Engelli hücre yasak değil, pahalıdır** (`Penalty`): yanlış öğrenilen engel yolu tümden kapatmasın.
- **Saat, oyunun arkada kaldığı süreyi düşer** (`PausedMs`): yoksa duran karakter "takıldı" sanılır.
- **Konum birden değişirse** (ölüm, ışınlanma) yürüyüş bırakılır, devam edilmez.
- **Yürümeden önce sohbet kapatılır:** açıksa W/A/D oraya yazılır.
- **`ClickGround`, `Teleport` null olabilir;** simülasyon oyunsuz çalışır. Kurucudaki temsilcileri (tuş, bekleme, konum, saat) koru.
- **`StuckDetector`'da EXP şartı kalmalı:** yerinde canavar kesen karakter takılmış değildir.

## Kontrol
`walker-sim.cs` (bkz. `tests`). Son sonuçlar: duz 200/200, kutu 60/60, gate 60/60, kurtar 198/200, engelli 56/80. `engelli` uzun duvar içindir ve bilinen sınırdır; öbürleri düşmemeli. Oyunda ölçülen: 77 yürüyüşün 77'si vardı, ortalama 13 sn.
