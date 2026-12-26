# Death: ölüm döngüsü

Karakteri hedef seviye ve EXP yüzdesine inene kadar öldürür. **Kaybedilen EXP geri gelmez.**

- `Progress`: seviye + yüzde tek eksende (`Total`), kalan ölüm sayısı (`Deaths`, aşağı yuvarlar).
- `DeathTask`: döngünün kendisi.

## Akış
1. Seviye ve EXP okunur, ölüm sayısı hesaplanır. Karakter zaten ölüyse önce doğulur (o ölüm sayılmaz).
2. `Die`: nokta girildiyse **önce oraya** yürünür, canavar orada aranır (`GoAndEngage`). Nokta 0 ise **hiç yürünmez**, doğulan yerde canavar beklenir.
3. `Engage`: Z ile hedef seçilir, adı doğrulanınca R'ye **bir kez** basılır. Önce Burning Skeleton, yoksa Skeleton Champion.
4. Ölüm penceresi görülünce EXP okunur, hedefe bakılır, sonra `Respawn` Confirm'e basar.

## Ezme
- **Hedefin altına asla inilmez.** Bir ölüm daha hedefin altına düşürecekse döngü biter ve **Confirm'e basılmaz**: doğan karakteri canavar yeniden öldürebilir, yerde yatan karakter EXP kaybetmez.
- **Kontrol sırası:** önce EXP oku, sonra hedefe bak, en son doğ. Sıra değişirse fazladan ölünür.
- **Sabit süreyle dönülmez.** Her adım bir olayı bekler (pencere açıldı, konum oturdu). `WatchdogSeconds` yalnız takılma emniyetidir.
- **R bir kez basılır;** yeniden basma yalnız ne yürüme ne hasar varsa yapılır. Yeni doğan karakter yanıp sönerken R işlemez.
- **Confirm yavaş tıklanır.** Hızlı tıklamayı oyun duymuyor; her denemede basılı tutma uzar.
- **Ölüm penceresi HP bitince hemen değil,** birkaç saniye sonra açılır (`WaitDeadOrAlive`).
- **Kayıp beklenenden çoksa durur** (premium yanlış seçilmiş olabilir). Bu kontrolü gevşetme.
- **Oyun arkada kalırsa** adım baştan yapılır (`InFront`). Arkadayken ölünmüşse o ölüm sayılır (`DiedSince`). Bu yüzden adımlar durumu ekrandan okur, değişkene güvenmez.
- **Kare yalnız oyun öndeyken alınır** (`CaptureOnlyInFront`): yoksa öndeki pencerenin görüntüsü okunur.
- **Genie ve otomatik pot kapalı olmalı.** Görev bunları kendisi kapatmaz, başlarken kullanıcıya söylenir.

## Gate
Yürürken sıkışınca, kullanıcı "Takılınca Gate skilli at" dediyse `CastGate` skille ışınlanır. Gate karakteri kapının bir yanına, ölüm öbür yanına bırakır; yürüyüş hep **o anki konumdan** yeniden çizilir. Sıkışınca Gate atma oyunda denenmedi, yalnız simülasyonda.

## Kontrol
Oyunda her deneme EXP götürür: kullanıcı açıkça izin vermeden çalıştırma.
