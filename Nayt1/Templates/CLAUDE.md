# Templates: gömülü şablon resimleri

Ekranda aranan küçük oyun parçaları. Exe'nin içine gömülür, `Finder.Template` adıyla açar.

| Dosya | Ne | Kullanan |
|---|---|---|
| `inventory`, `warehouse` | Pencere başlıkları | `StorageScreen` |
| `quantity`, `quantity_lit` | Miktar kutusunun Confirm düğmesi (normal ve parlak hâli) | `QuantityBox` |
| `genie`, `genie_window`, `genie_attack` | Genie paneli, ayar penceresi, Attack satırı | `Genie` |
| `death` | Ölüm penceresi | `DeathTask` |
| `target_burning`, `target_champion` | Hedef adı: beyaz harf, siyah kontur, gri = sayma | `Hud` |
| `exp`, `digits` | EXP etiketi ve rakamları | `Hud` |
| `bag`, `figure`, `sword` | Çanta ve silah göstergesi | `Indicator`, `Vision` |
| `town` | Town düğmesi | `Town` |
| `chat_input` | Sohbet satırının düğmesi | `Chat` |

## Ezme
- **Yeniden boyutlandırma, yeniden kaydetme, "temizleme" yapma.** Pikseller oyundan birebir alındı.
- **Ölçü 1920x1080 kaydıdır;** başka ölçek kodda üretilir.
- **Kırpma sınırını değiştirme:** koddaki uzaklıklar şablonun **sol üst köşesine** göredir.
- **Yeni şablon** kayıpsız (PNG) oyun karesinden kesilir ve csproj'a `EmbeddedResource` olarak eklenir. Eklenmezse derleme geçer, çalışırken hata verir.
