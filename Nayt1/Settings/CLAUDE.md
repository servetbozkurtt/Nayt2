# Settings: kullanıcı ayarları

`Profile` exe'nin yanındaki `profile.json` dosyasına yazılır; ayarlar programla birlikte taşınır.

- `Profile`: bütün ayarlar ve varsayılanları.
- `Item`: listedeki eşya (simge, seçim, üstte kalacak adet). `ItemChoice`: "Ne olsun" metinleri ve `Item`'a çevrimi.
- `TimedSkill`: Skill / Pot sekmesinin bir satırı.

## Ezme
- **Alan adını değiştirme ya da silme.** JSON adla okunur; değişirse kullanıcının ayarı sessizce kaybolur.
- **Yeni alanın varsayılanı kurucuda verilir.** Eski dosyada alan yoksa o değer geçerli olur. Otomatik işlerin varsayılanı **kapalıdır**.
- **`set` erişimcileri kullanılmıyor görünse de gerekir** (örneğin `UiScale`): JSON okuyucu kullanır.
- **Kayıt önce geçici dosyaya yazılır,** sonra yer değiştirir; yarım dosya kalmasın.
- **Koordinatlarda 0 "belirlenmemiş" demektir** (`GenieX`, `DeathX`).
- **Eşya simgesi Base64 görüntüdür.** Biçimi değişirse eski profiller eşleşmez.
- Buraya oyun ya da ekran kodu koyma.
