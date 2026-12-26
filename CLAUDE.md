# Nayt1: çalışma kuralları

Knight Online için yardımcı program (C# WinForms, .NET Framework 4.8). Oyunun ekranına bakar, tuş ve fare gönderir.

## Önce oku (zorunlu)
1. Bir klasördeki dosyayı değiştirmeden önce **o klasörün `CLAUDE.md` dosyasını oku.** Kendiliğinden yüklenmediyse elle aç.
2. Değişiklik başka klasörü etkiliyorsa (çağıran ya da çağrılan) onun `CLAUDE.md` dosyasını da oku.
3. "Ezme" başlığındaki bir kuralı değiştirmen gerekiyorsa önce kullanıcıya söyle.
4. Davranış ya da kural değişirse **aynı işte** ilgili `CLAUDE.md` dosyasını güncelle.

## Klasörler (`Nayt1/` altında)
| Klasör | Konu |
|---|---|
| [UI](Nayt1/UI/CLAUDE.md) | Pencere, sekmeler, izleme, görev başlatma |
| [Storage](Nayt1/Storage/CLAUDE.md) | VIP deposu, Magic Bag, çöp, tarama |
| [Death](Nayt1/Death/CLAUDE.md) | Ölüm döngüsü |
| [Genie](Nayt1/Genie/CLAUDE.md) | Genie paneli ve Attack anahtarı |
| [Movement](Nayt1/Movement/CLAUDE.md) | Yürüme, engel, takılma, Town |
| [Screen](Nayt1/Screen/CLAUDE.md) | Ekrandan okuma |
| [Input](Nayt1/Input/CLAUDE.md) | Oyun penceresi, tuş, fare |
| [Tasks](Nayt1/Tasks/CLAUDE.md) | Görevlerin ortak tabanı |
| [Settings](Nayt1/Settings/CLAUDE.md) | Profil |
| [Diagnostics](Nayt1/Diagnostics/CLAUDE.md) | Geliştirici logu |
| [Templates](Nayt1/Templates/CLAUDE.md) | Gömülü şablon resimleri |
| [tests](Nayt1/tests/CLAUDE.md) | Görüntü testleri ve yürüyüş simülasyonu |

Bağımlılık yönü: `UI` → görev klasörleri (`Storage`, `Death`, `Genie`, `Movement`) → `Screen`, `Input`. Tersi yok: görev kodu `UI` içindeki bir sınıfı kullanmaz. `Settings` ve `Diagnostics` her yerden kullanılır. Bütün sınıflar tek `Nayt1` ad alanındadır.

## Her yerde geçerli kurallar
1. **Oyunla temas yalnız `Game` üzerinden:** ekran görüntüsü ve `SendInput`. Bellek okuma, DLL enjekte etme, paket değiştirme, anti-cheat'ten gizlenme kodu yazılmaz.
2. **Emin değilsen basma.** Okuyucular emin olamayınca `null` döner; çağıran tahmin yürütmez, bekler ya da durur. Eşya kaybı ve EXP kaybı geri alınamaz.
3. **Başka PC'de de çalışmalı.** Sabit ekran koordinatı yazma. Çözünürlük, pencere yeri, saydamlık, Genie paneli ve skill barı yeri kullanıcıya göre değişir (bkz. `Screen`).
4. **Sonucu ekrandan doğrula.** Tıklamak yetmez: pencere kapandı mı, eşya yuvadan çıktı mı, konum değişti mi diye bakılır. Sabit süreye güvenilmez.
5. **Oyun arkaya düşebilir.** Uzun işler durmaz, bekler ve ekrana yeniden bakıp sürer (bkz. `Input`).
6. **Oyundaki Confirm düğmelerine fareyle basılır,** Enter ile değil: pencere yoksa Enter sohbeti açar.
7. **Seçenek kutuları kapalı gelir.** Kullanıcı açmadan hiçbir otomatik iş başlamaz.
8. **Her sekmenin kendi durdurma düğmesi vardır** ve görev beklerken de çalışır.
9. **HP/MP pot ve heal** yalnız Skill / Pot sekmesinin işidir; başka kod basmaz.
10. **Ortak işi kopyalama:** yürüme `Walker`, pencere arama `WindowFinder`/`Finder`, tuş ve tıklama `Game`.

## Derleme ve kontrol
- MSBuild ile `Nayt1/Nayt1.csproj` (Debug ve Release). Kod dosyaları csproj'da tek tek yazılıdır: yeni dosyayı eklemeyi unutma.
- Program açıkken `bin\Release\Nayt1.exe` kilitlidir. Kullanıcının programını kapatma; başka klasöre derle.
- Her değişiklikten sonra [tests](Nayt1/tests/CLAUDE.md) içindeki testler çalıştırılır.
- Testler oyunun kendisini denemez. Oyunda denenmemiş davranışı "çalışıyor" diye bildirme.

Amaç ve ilk tasarım [PLAN.md](PLAN.md) içindedir. PLAN eski kalmış olabilir: çelişirse klasörün `CLAUDE.md` dosyası ve kod geçerlidir.
