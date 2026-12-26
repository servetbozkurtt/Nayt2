# Storage: çantayı boşaltma

Çantadaki eşyayı kullanıcının seçimine göre VIP deposuna, Magic Bag'e ya da çöpe götürür.

## Parçalar
| Dosya | Görev |
|---|---|
| `StoreTask` | Sırayı yönetir, kendisi tıklamaz |
| `StorageScreen` | Pencere açma/kapama, yerini bulma, yuva okuma. Eşya seçimini bilmez |
| `ItemRules` | Hangi eşya nereye. Ekrana ve oyuna dokunmaz |
| `WarehouseTransfer` | Çantadan VIP'e (sağ tık) |
| `MagicBagTransfer` | Çantadan Magic Bag'e (sürükleme) |
| `TrashDisposer` | Çöp kutusuna atma ve onay |
| `FullnessCheck` | Her yer dolu mu (Town şartı) |
| `InventoryScanner` | "Çantayı tara" |
| `QuantityBox` | VIP'in miktar kutusu: okuma, yazma, onay |
| `Weight` | Envanterdeki ağırlık yazısı |

## Akış
Envanteri aç → çöp → VIP → Magic Bag → (istenirse) doluluk → kapat. VIP açılmazsa (key yok) görev bozulmaz, eşyalar Magic Bag'e gider. `WeightOnly` yalnız çöp, `CheckOnly` yalnız doluluk yapar.

## Yer kuralları
- **VIP'e giren eşya** Magic Bag'e kalmaz; VIP'in almadığı (depolanamaz) eşya Magic Bag'e gider.
- **"Sadece Magic Bag'e al"** seçilen VIP'e hiç gönderilmez.
- **"Üstte kalacak adet"** olan eşya Magic Bag'e gitmez: bag yığını bölmez.
- **Listede olmayan eşya** yalnız `MoveOthers` açıksa taşınır. Liste boşsa bu ayar kapalı sayılır, yoksa her şey taşınırdı.

## Ezme
- **Yanlış eşya geri gelmez.** Çöpe yalnız "Çöpe at" seçilen simge gider. Eşleşme simgeyledir: **aynı simgeli bütün yığınlar** atılır.
- **Plan kontrolü (`WithPlan`, `PlanChangedException`) kaldırılmaz.** Oyun arkada kalırken VIP penceresi kapanabilir; o durumda sağ tık eşyayı kullanır ya da giydirir. Her tıklama, kare alındığından beri beklenmediyse yapılır; beklendiyse baştan bakılır.
- **`Snapshot` önce imleci çeker** (`Park`): yuva vurgusu ve ipucu kutusu karşılaştırmayı bozar.
- **Yuvalar tek kareden okunur.** Yuva başına kare almak ~5 sn sürüyordu.
- **Envanter tuşu aç/kapa yapar.** Basmadan önce iki kez bakılır, yoksa açık envanter kapanır.
- **Pencere kayarak açılır.** `WaitFor` iki ölçüm aynı yerde olmadan yeri kullanmaz.
- **Magic Bag paneli kapalıyken** yuvaların yerinde oyun sahnesi görünür ve "dolu" sanılır. Önce `OpenBagPanel`.
- **`SkillBar.Hold`** miktar kutusu açıkken skill tuşlarını durdurur: rakam kutuya yazılıp adedi değiştirirdi. `finally` içinde bırakılır.
- **Eşya tıklaması hızlı, onay tıklaması yavaştır** (`RightClick` / `Click`). İkisini karıştırma.
- **Sağ tıktan sonra 120 ms beklenir**; imleç hemen çekilirse oyun tıklamayı yutar.
- **Adet ya da ağırlık okunamazsa** yığına dokunulmaz, ağırlığa bağlı çöp atılmaz.
- **Deneme modu (`dryRun`)** hiçbir eşyaya dokunmaz. Yeni bir taşıma eklersen ona da koy.

## Kontrol
Bu klasör değişince oyunda önce "Deneme modu" ile, sonra değersiz bir eşyayla denenmeli. Görüntü testleri yalnız okumayı sınar, tıklamayı değil.
