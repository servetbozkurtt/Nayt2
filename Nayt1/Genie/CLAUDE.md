# Genie: oyunun kendi otomatiği

Farmı oyunun **Knight Genie** özelliği yapar. Bu klasör aktarım ve kurtarma sırasında onu susturur, sonra geri açar.

- `GeniePanel`: paneli bulur, çalışıyor/durmuş okur, başlatır/durdurur, ayar penceresini açar.
- `GenieAttack`: ayar penceresindeki Attack anahtarı (On/Off).
- `GenieCycle`: "Attack Off → (nokta varsa) yürü → iş → Attack On" akışı. Aktarım ve kurtarma bunu kullanır.

## Neden Attack Off
Genie koşup skill basarken VIP penceresi açılmaz ya da hemen kapanır. Genie'yi **durdurmak** yerine Attack kapatılır: durdurulunca yeniden başlatmak için ~65 sn beklemek gerekiyor.

## Ezme
- **Genie durdurulmaz.** Tek istisna: Town atıldıysa durdurulur (karakter artık farm yerinde değil).
- **Attack her durumda geri açılır.** İş hata verse de açılır. İptal edilirse açılamaz; o zaman kullanıcıya "Off kalmış olabilir" yazılır. Bu uyarıyı silme.
- **Genie çalışmıyorsa** Attack'a dokunulmaz, iş yine yapılır.
- **Durum okunamıyorsa düğmeye basılmaz** (`Unknown`): körlemesine basmak ters duruma geçirir.
- **Panel sürüklenebilir.** Yeri adından bulunur; önce sağ üst, bulunamazsa bütün ekran. Sabit koordinat yazma.
- **Simge ayrımı doluluktandır:** kare (çalışıyor) kutusunu doldurur, üçgen (durmuş) yarım doldurur. Renk ikisinde de aynıdır.
- **Pot/heal burada basılmaz.**
- Genie açılınca kendi başlangıç noktasına döner; aktarım noktasından geri yürütmek gerekmez.
