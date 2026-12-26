# Diagnostics: geliştirici logu

`DevLog` exe'nin yanına `nayt1.debug.log` yazar. **Hata ararken ilk bakılacak yer burasıdır.**

Satır: `zaman [iş parçacığı] [alan] mesaj @Dosya.Metot:satır`. Sondaki yer derleme anında kendiliğinden eklenir.

| Dosya | Kim için |
|---|---|
| `nayt1.debug.log` | Geliştirici: ölçüm, koordinat, skor, istisna |
| `nayt1.log` | Kullanıcı: pencerede görünen sade günlük |
| `debug_*.png` | Başarısız adımın ekran karesi |

## Kurallar
- **Neden yaz, yalnız ne değil:** ölçülen değer, eşik, deneme sayısı, süre. Başka PC'deki sorun yalnız bu dosyadan çözülür.
- **Kullanıcının görmesi gereken** `log(...)` ile yazılır; o da buraya düşer. Yalnız teknik ayrıntı `DevLog.Write` ile.
- **İstisnayı `DevLog.Error` ile yaz,** yığın izi kalsın.
- **Log yazmak programı durdurmaz:** yazma hatası yutulur. Bunu bozma.
- **8 MB dolunca** eskisi `.old` olur, tek yedek kalır.
- `Start` çağrılmadıysa hiçbir şey yazılmaz (testler böyle çalışır).
- Şifre ve hesap bilgisi yazma.
