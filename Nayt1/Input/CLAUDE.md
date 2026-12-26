# Input: oyunla temas

Oyuna dokunan tek yer. Her tuş, tıklama ve ekran karesi `Game` üzerinden geçer.

- `Game`: pencereyi bulma, kare alma, tuş, tıklama, sürükleme, bekleme.
- `Chat`: sohbet yazma satırı açıksa kapatır.
- `SkillBar`: skill sayfası + rakam basma ve `Hold` kilidi.

## Oyun arkaya düşünce
Üç davranış vardır, görev başında seçilir:
- **Hiçbiri verilmezse:** girdi hata verir, iş durur.
- **`PauseLog` verilirse** (aktarım, kurtarma): basılı tuşlar bırakılır, tam o yerde beklenir, öne gelince sürer.
- **`CaptureOnlyInFront`** (ölüm döngüsü): kare almak da hata verir; adım baştan yapılır.

Bekleme her çağrının içine girebilir. Ekrana bakıp karar veren kod `Pauses` değerini saklar ve girdiyi `WithPlan` ile yollar: araya bekleme girdiyse basılmaz, `PlanChangedException` gelir.

## Ezme
- **Oyun önde değilken girdi gönderilmez.** Tuş kullanıcının başka programına giderdi.
- **Kare ekrandan kopyalanır.** Oyun arkadaysa öndeki pencere okunur; çağıran buna hazır olmalı.
- **`Release` oyunu ~0,1 sn öne alır.** Oyun arkadayken tuşun bırakıldığını duymaz, karakter yürümeyi sürdürür. Gereksiz görünür ama silme.
- **`KeyDown` her zaman `finally` içinde `KeyUp` ister.**
- **Tıklama süreleri kayıttan ölçüldü** (`HoverMs`, `HoldMs`, `SettleMs`). Kısaltılınca oyun tıklamayı yutuyor. Yuva sağ tıkı ise hızlıdır.
- **Tuşlar tarama koduyla gider** (`wScan`), oyun sanal tuşu görmez diye değiştirme.
- **Beklemek için `Thread.Sleep` değil `game.Wait`:** Durdur düğmesi ancak öyle hemen etkili olur.
- **Sohbette yazı varsa önce silinir,** sonra Enter: yoksa yazı herkese gider. Esc satırı kapatmıyor.
- **İmleç ekranın dışına değil, `Park` noktasına çekilir.**
- **Oyun yönetici olarak çalışıyorsa program da öyle çalışmalı;** yoksa `SendInput` reddedilir.
