# tests: oyunsuz kontrol

## Görüntü testleri
`detectors.ps1`, `fixtures` içindeki oyun karelerini **`bin\Debug\Nayt1.exe`** ile okur. Önce Debug derle:

    powershell -NoProfile -ExecutionPolicy Bypass -File tests\detectors.ps1

Her satır `ok` ya da `HATA` ile başlar. Beklenen: 79 ok, 0 HATA.

## Yürüyüş simülasyonu
`walker-sim.cs` gerçek `Walker` sınıfını yapay haritada yürütür. `csc` ile, `-r:Nayt1.exe -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:Microsoft.CSharp.dll` vererek derlenir; `Nayt1.exe` aynı klasörde olmalı. Çıktıyı projenin dışına koy.

| Komut | Ne sınar | Son sonuç |
|---|---|---|
| `duz 200 0` | Engelsiz yol | 200/200 |
| `kutu 60 0` | Yapılar ve engel hafızası | 60/60, 60/60 |
| `gate 60` | Sıkışınca ışınlanma | 60/60 |
| `kurtar 200` | Takılma kurtarma | 198/200 |
| `engelli 80 1` | Uzun duvar (bilinen sınır) | 56/80 |

Sona `fare` eklenince ilk hareket fareyle yapılır (`duz`, `kutu`, `engelli`). Rastgelelik sabittir: sayı değiştiyse kod değişmiştir.

## Kurallar
- **Okuma hatası düzeltilince o kare `fixtures` içine eklenir** ve testi yazılır. Kare PNG olmalı.
- **Testi geçirmek için beklenen değeri değiştirme.** Önce kareye bak.
- **Kareleri küçük tut:** gereken bölgeyi kes. Video ve zip buraya konmaz.
- **Bu testler tıklamayı ve oyunun tepkisini sınamaz.**
