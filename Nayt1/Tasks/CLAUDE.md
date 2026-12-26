# Tasks: görevlerin ortak tabanı

- `TaskBase`: `StoreTask` ve `DeathTask` bundan türer. Ortak alanlar: `game`, `log`, `windows` (pencere arama).
- `TaskResult`: sonuç, mesaj, hata. `TaskState`: durum adları.

## Mantık
- Alt sınıf `RunAsync` yazar. Dışarıdan `Run` çağrılır; görev iş parçacığında **eşzamanlı** çalışır.
- `Run` iptali `OperationCanceledException`, hatayı kendi istisnasıyla dışarı verir. `Form1.Start` bunları yakalayıp günlüğe yazar.
- Bir görev nesnesi **bir kez** çalışır. Yeniden çalıştırmak için yenisini oluştur.

## Ezme
- **Durdurma `TaskBase` üzerinden değildir.** Arayüz, `Game`'e verilen iptal anahtarını iptal eder; `game.Wait` ve her girdi orada kesilir. Görevde `game.Wait` dışında bekleme kullanma.
- **`OperationCanceledException` yutulmaz.** Genel `catch (Exception)` yazarken önce onu ayır.
- Bu tabana yalnız bütün görevlerin kullandığı şey konur.
