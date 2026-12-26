using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;

namespace Nayt1
{
    /// <summary>
    /// Ölüm döngüsü: hedef seviye/EXP'e inene kadar canavara öldürt, doğ, tekrarla.
    /// Süreler sabit değil, olaylara bağlı (Burning Skeleton çok vurur, Skeleton Champion az: ölüm süresi değişir).
    /// </summary>
    public class DeathTask : TaskBase
    {
        static readonly Point Message = new Point(812, 476), Confirm = new Point(958, 645);

        /// <summary>Hiçbir olay olmadan (ölüm penceresi vb.) beklenebilecek en uzun süre; yalnızca takılma emniyeti, tempo değil.</summary>
        const int WatchdogSeconds = 300;

        readonly Progress target;
        readonly double loss;
        readonly int? knownLevel; // kullanıcının elle girdiği seviye: ekrandan okunana tercih edilir
        readonly Point? hunt; // canavarın arandığı nokta: her doğuştan sonra buraya koşulur (null = belirlenmemiş: hiç yürünmez)
        readonly Walker walker;
        Point? lastPos;     // en son okunan konum (yalnızca teşhis ve doğma yüklemesi için)

        /// <param name="game">The game window.</param>
        /// <param name="target">Target progress.</param>
        /// <param name="loss">EXP loss per death.</param>
        /// <param name="log">Logging action.</param>
        public DeathTask(Game game, Progress target, double loss, Action<string> log, int? knownLevel = null, Point? hunt = null, Action pressGate = null)
            : base(game, log)
        {
            Id = $"DeathTask_{Guid.NewGuid():N}";
            Name = "Death Task";
            Priority = TaskPriority.High;

            // Çözünüm bağımsızlığı: mevcut oyun penceresi boyutuna göre ölçekleme
            var clientSize = game.Client().Size;
            ResolutionContext.Update(clientSize);
            DevLog.Write("Ölüm", "DeathTask oluşturuldu: istemci=" + clientSize + " hedef=" + target + " ölüm başı kayıp=%" + loss);

            this.target = target;
            this.loss = loss;
            this.knownLevel = knownLevel;
            this.hunt = hunt;
            walker = new Walker(game, log);
            if (pressGate != null) walker.Teleport = () => CastGate(pressGate);
        }

        protected override async Task<TaskResult> RunAsync(CancellationToken cancellationToken)
        {
            try
            {
                log("Death task started.");
                game.CaptureOnlyInFront = true;
                InFront(() => Chat.Close(game));

                int? screenLevel = knownLevel ?? InFront(ReadLevel);
                DevLog.Write("Ölüm", "Ekrandan okunan seviye=" + (screenLevel.HasValue ? screenLevel.Value.ToString() : "OKUNAMADI (sol üst 'LvNN' yazısı eşleşmedi)"));
                if (!screenLevel.HasValue) throw new InvalidOperationException("Ekrandan seviye okunamadı.");
                var now = new Progress { Level = screenLevel.Value, Exp = InFront(ReadExp) };
                int expected = Progress.Deaths(now, target, loss);
                if (expected == 0)
                {
                    log("Bir ölüm daha hedefin altına düşürür: " + now + " (hedef " + target + ", ölüm başı %" + loss + ")");
                    return new TaskResult(TaskState.Completed, "Hedefe daha fazla ölünemez (altına düşülür).");
                }

                if (InFront(() => DeathMessage(true) != null))
                {
                    // Bu ölümün EXP kaybı yukarıda okunan değere çoktan yansıdı: döngüde sayılırsa hiç gelmeyecek bir düşüş beklenir.
                    log("Karakter zaten ölü: önce doğuluyor.");
                    RespawnAfter(now);
                }

                // Tahminin biraz üstünde kesin sınır: seviye geçişlerinde yüzde tam tutmaz.
                int limit = expected + (now.Level - target.Level) + 2;
                log($"Şu an {now}, hedef {target}: {expected} ölüm (hedefin altına inmez).");

                for (int deaths = 1; deaths <= limit; deaths++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    DevLog.Write("Ölüm", "--- Döngü " + deaths + "/" + limit + " başladı, şu an " + now);
                    var loopWatch = System.Diagnostics.Stopwatch.StartNew();
                    var before = now;
                    Progress after = InFront(() =>
                    {
                        // Oyun arkadayken ölünmüş olabilir (kullanıcı doğurmuş bile olsa): o ölüm sayılır, bir daha ölünmez.
                        if (interrupted && DiedSince(before)) log("Oyun arkadayken ölünmüş: bu ölüm sayılıyor.");
                        else if (DeathMessage() == null) Die();
                        else DevLog.Write("Ölüm", "Ölüm penceresi zaten açık, saldırı atlandı.");
                        return ReadAfterDeath(before);
                    });
                    double lost = now.Total - after.Total;
                    log($"{deaths}. ölüm: {after} (kayıp %{lost.ToString("0.00")})");

                    // Hedefin altına inmemeli: bir ölüm daha hedefin altına düşürecekse dur. Karakter doğurulmaz: doğma yerinde
                    // sahipsiz bekleyen karakteri canavarlar yeniden öldürüp hedefin altına düşürüyor; ölüyken EXP gitmez.
                    if (after.Total - loss < target.Total - 1e-9)
                    {
                        log($"Hedefe ulaşıldı: {after} (bir ölüm daha hedefin altına düşürür). Karakter yerde bırakıldı, doğmak için oyunda Confirm'e basın.");
                        return new TaskResult(TaskState.Completed, $"Hedefe ulaşıldı: {after}");
                    }

                    RespawnAfter(after);
                    DevLog.Write("Ölüm", "Döngü " + deaths + " bitti: " + loopWatch.Elapsed.TotalSeconds.ToString("0.0") + " sn, kayıp=%" + lost.ToString("0.00"));
                    if (!interrupted && after.Level == now.Level && lost > loss * 1.5)
                        throw new InvalidOperationException("Kayıp beklenenden yüksek (premium seçimini kontrol edin).");
                    now = after;
                }
                throw new InvalidOperationException($"Ölüm sınırına ({limit}) ulaşıldı, hedefe inilemedi.");
            }
            catch (OperationCanceledException)
            {
                log("Death task cancelled.");
                return new TaskResult(TaskState.Cancelled, "Death task iptal edildi.");
            }
            catch (Exception ex)
            {
                DevLog.Error("Ölüm", ex);
                log($"Death task error: {ex.Message}");
                return new TaskResult(TaskState.Failed, $"Death task hatası: {ex.Message}", ex);
            }
        }

        bool interrupted; // görev sırasında oyun en az bir kez arkada kaldı

        /// <summary>
        /// Adımı oyun öndeyken çalıştırır. Adım sürerken başka pencere öne geçerse görev düşmez: oyun öne gelene kadar beklenir ve
        /// adım baştan yapılır (bu yüzden adımlar durumu ekrandan yeniden okumalı).
        /// </summary>
        T InFront<T>(Func<T> step)
        {
            while (true)
            {
                try { return step(); }
                catch (InvalidOperationException ex) when (!game.InFront)
                {
                    interrupted = true;
                    log("Oyun arkada kaldı: öne gelince devam edilecek (vazgeçmek için Durdur).");
                    DevLog.Write("Ölüm", "Adım kesildi: " + ex.Message);
                }
                game.WaitForFront();
                log("Oyun öne geldi: devam ediliyor.");
            }
        }

        void InFront(Action step) { InFront(() => { step(); return true; }); }

        /// <summary>EXP, verilen değerden bu yana ölüm kadar düştü mü (yüzde yükseldiyse seviye düşmüştür).</summary>
        bool DiedSince(Progress before)
        {
            double exp = ReadExp();
            return exp < before.Exp - loss / 2 || exp > before.Exp + 50;
        }

        /// <summary>Kaybı sayılmış ölümden sonra doğar. Araya oyunun arkada kaldığı bir süre girdiyse yeni ölüm döngüde sayılsın diye dokunulmaz.</summary>
        void RespawnAfter(Progress counted)
        {
            InFront(() =>
            {
                if (interrupted && DiedSince(counted)) return;
                if (WaitDeadOrAlive()) Respawn();
            });
        }

        /// <summary>Ölüm penceresi HP bittikten birkaç saniye sonra açılır: pencere açılınca true, karakter yaşıyorsa false.</summary>
        bool WaitDeadOrAlive()
        {
            for (int i = 0; i < 50; i++)
            {
                using (var frame = game.Capture())
                {
                    if (DeathMessage(frame, i % 10 == 0) != null) return true;
                    double? hp, mp;
                    Hud.Vitals(frame, out hp, out mp);
                    if (hp.HasValue) return false;
                }
                game.Wait(300);
            }
            return true; // Respawn, pencereyi bulamazsa açıklayan hatayı verir
        }

        /// <summary>Seviye: art arda iki karede aynı okununca kabul edilir (tek kare, üstüne binen bir yazı yüzünden yanıltabilir).</summary>
        public int? ReadLevel()
        {
            int? previous = null;
            for (int i = 0; i < 8; i++)
            {
                if (i > 0) game.Wait(150);
                int? level = ReadLevelOnce();
                if (level != null && level == previous) return level;
                previous = level;
            }
            return null;
        }

        int? ReadLevelOnce()
        {
            using (var frame = game.Capture())
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                int? level = Hud.Level(frame);
                DevLog.Write("Ölüm", "Seviye okuma: " + (level.HasValue ? level.Value.ToString() : "null") + " [" + Hud.LastLevelTrace + "] (" + watch.ElapsedMilliseconds + " ms, kare=" + frame.Width + "x" + frame.Height + ")");
                return level;
            }
        }

        public double ReadExp()
        {
            for (int i = 0; i < 10; i++)
            {
                using (var frame = game.Capture())
                {
                    double? exp = Hud.Exp(frame);
                    if (exp != null) { DevLog.Write("Ölüm", "EXP okundu: " + exp.Value.ToString("0.00") + " (deneme " + (i + 1) + ")"); return exp.Value; }
                    DevLog.Write("Ölüm", "EXP okunamadı (deneme " + (i + 1) + "/10): 'exp' etiketi bulunamadı ya da rakamlar tanınmadı");
                }
                game.Wait(300);
            }
            throw new InvalidOperationException("EXP okunamadı.");
        }

        /// <summary>Oyundaki konum yazısını okur ("Karus 1045, 986"). Okunamazsa null (neden logda).</summary>
        Point? ReadPosition(Bitmap frame = null)
        {
            bool own = frame == null;
            if (own) frame = game.Capture();
            try
            {
                var p = Hud.Position(frame);
                if (p == null) DevLog.Write("Ölüm", "Konum okunamadı: " + Hud.LastPositionTrace);
                else lastPos = p;
                return p;
            }
            finally { if (own) frame.Dispose(); }
        }

        /// <summary>
        /// Ölene kadar: hedef seç, seçili doğrulanınca R'ye BİR kez bas (otomatik saldırı; canavara kendisi yürür), ölüm
        /// penceresini bekle. Hedef kaybolursa (canavar öldü) yenisini seçip yine bir kez R basar.
        /// </summary>
        void Die()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            // Nokta girildiyse öncelik oraya gitmektir; girilmediyse karakter yürütülmez, doğduğu yerde canavar beklenir.
            string current = GoAndEngage();
            if (current == null) { RecordDeath(watch); return; }
            var sinceTarget = System.Diagnostics.Stopwatch.StartNew(); // canavar beklenen süre takılma sayılmaz
            int futile = 0; // R'ye basıldığı hâlde ne yürüme ne hasar olan tur sayısı

            // Yeni doğan karakter yanıp söner (koruma süresi): bu sırada R canavara yürütmez. Karakter ne yürüyorsa ne de
            // hedefin canı düşüyorsa (≈2 sn) hedef hâlâ seçiliyken R'ye yeniden basılır; tam doğunca canavara yönelir.
            int polls = 0, misses = 0, idle = 0;
            Point? prevPos = null; double? prevHp = null;
            while (true)
            {
                game.Wait(300);
                if (sinceTarget.Elapsed.TotalSeconds > WatchdogSeconds)
                    throw new InvalidOperationException(WatchdogSeconds + " sn içinde ölünmedi (takılma emniyeti). Hedef=" + current + ", son konum=" + (lastPos.HasValue ? lastPos.Value.ToString() : "?"));
                using (var frame = game.Capture())
                {
                    if (DeathMessage(frame, ++polls % 12 == 0) != null) { RecordDeath(watch); return; }
                    var pos = ReadPosition(frame);
                    var hp = Hud.TargetHealth(frame);
                    bool moved = pos.HasValue && prevPos.HasValue && Distance(pos.Value, prevPos.Value) >= 1;
                    bool fighting = hp.HasValue && prevHp.HasValue && Math.Abs(hp.Value - prevHp.Value) >= 0.01;
                    prevPos = pos; prevHp = hp;
                    if (moved || fighting) { idle = 0; futile = 0; }
                    else if (++idle >= 4 && hp.HasValue)
                    {
                        idle = 0;
                        futile++;
                        game.Press(Keys.R);
                        DevLog.Write("Ölüm", "Hareket/hasar yok (≈1,5 sn): R yeniden basıldı (yeni doğan koruması olabilir). Konum=" + (pos.HasValue ? pos.Value.ToString() : "?") + " hedef canı=" + hp.Value.ToString("0.00"));
                    }
                    if (futile >= 8) DevLog.Write("Ölüm", "Seçili canavara ulaşılamıyor (arada engel olabilir): " + (hunt != null ? "belirlenen noktaya yürünüyor." : "yeniden hedef seçiliyor."));
                    else if (polls % 3 != 0) continue;
                    // İki ardışık "seçili değil" = hedef öldü/kayboldu.
                    else if (Hud.IsTargeted(frame, current)) { misses = 0; continue; }
                    else if (++misses < 2) continue;
                    else DevLog.Write("Ölüm", "'" + current + "' artık seçili değil (öldü/kayboldu): yeni hedef seçiliyor.");
                }
                misses = 0;
                bool unreachable = futile >= 8;
                futile = 0;
                current = unreachable ? GoAndEngage() : Engage();
                if (current == null) { RecordDeath(watch); return; }
                sinceTarget.Restart();
            }
        }

        /// <summary>
        /// Gate skilli: karakteri doğma noktasının çevresine ışınlar (oyunda ~2 sn, her seferinde birkaç birim farklı yere). Işınlandığı
        /// konumun değişmesinden anlaşılır; büyü kesildiyse ya da bekleme süresindeyse false.
        /// </summary>
        bool CastGate(Action press)
        {
            if (DeathMessage() != null) return false;
            var before = walker.Position();
            if (before == null) return false;
            log("Karakter sıkıştı (" + before.Value.X + "," + before.Value.Y + "): Gate atılıyor.");
            game.Wait(300); // koşarken büyü başlamaz
            press();
            for (int i = 0; i < 20; i++)
            {
                game.Wait(300);
                var now = ReadPosition();
                if (now == null || Distance(now.Value, before.Value) < 2) continue;
                game.Wait(700); // ışınlanma yerine otursun
                log("Gate ile çıkıldı: " + now.Value.X + "," + now.Value.Y + ", buradan yürünüyor.");
                return true;
            }
            log("Gate işlemedi (bekleme süresi, büyü kesildi ya da tuş/sayfa yanlış): yürüyerek çıkılmaya çalışılıyor.");
            return false;
        }

        /// <summary>Belirlenen noktaya yürür (varsa) ve orada hedef seçip saldırır; yolda ya da ararken ölünürse null.</summary>
        string GoAndEngage()
        {
            if (hunt != null)
            {
                bool there = walker.WalkTo(hunt.Value, 120000, () => DeathMessage() != null);
                if (DeathMessage() != null) return null;
                if (!there) log("Belirlenen noktaya varılamadı: canavar bulunulan yerde aranıyor.");
            }
            return Engage();
        }

        void RecordDeath(System.Diagnostics.Stopwatch watch)
        {
            DevLog.Write("Ölüm", "Ölüm penceresi görüldü: " + watch.Elapsed.TotalSeconds.ToString("0.0") + " sn sonra");
        }

        string FindTarget(int turns, int looks)
        {
            return SelectTarget(Preferred, turns, looks) ?? SelectTarget(Fallback, turns, looks);
        }

        /// <summary>
        /// Z ile hedef seçip R ile saldırıyı başlatır. Menzilde canavar yoksa nokta belirlenmişse onun etrafında kısa yürüyüşlerle
        /// (Walker) aranır; belirlenmemişse yürünmez, canavar gelene kadar olduğu yerde beklenir. Ölüm penceresi açılırsa null döner.
        /// R yalnızca hedef SEÇİLİ doğrulandıktan sonra basılır.
        /// </summary>
        string Engage()
        {
            for (int attempt = 1; hunt == null || attempt <= 60; attempt++)
            {
                string name = FindTarget(2, 2);
                if (DeathMessage() != null) { DevLog.Write("Ölüm", "Hedef seçilirken ölüm penceresi açıldı."); return null; }
                if (name != null)
                {
                    log($"Hedef: {name}");
                    game.Press(Keys.R); // tek seferlik otomatik saldırı
                    DevLog.Write("Ölüm", "R basıldı (hedef '" + name + "' seçili doğrulanmıştı).");
                    return name;
                }
                if (hunt == null)
                {
                    if (attempt % 30 == 1) log("Yakında canavar yok: olduğu yerde bekleniyor (koşulacak nokta girilmedi).");
                    game.Wait(1000);
                    continue;
                }
                var next = SearchPoint(hunt.Value, attempt);
                DevLog.Write("Ölüm", "Menzilde canavar yok (arama " + attempt + "): " + next + " noktasına yürünüyor.");
                walker.WalkTo(next, 20000, () => DeathMessage() != null);
            }
            throw new InvalidOperationException("60 aramada canavar bulunamadı (menzilde canavar yok).");
        }

        /// <summary>Arama noktaları: belirlenen noktanın çevresinde 8-16 birimlik halka.</summary>
        static Point SearchPoint(Point center, int attempt)
        {
            double angle = attempt * 135 * Math.PI / 180, radius = 8 + 4 * (attempt % 3);
            return new Point(center.X + (int)Math.Round(radius * Math.Cos(angle)), center.Y + (int)Math.Round(radius * Math.Sin(angle)));
        }

        /// <summary>Z ile en yakın düşmanı seç, adı verilen canavarlardan biri seçildiyse adını döndür.</summary>
        string SelectTarget(string[] names, int turns = 3, int looks = 2)
        {
            for (int turn = 1; turn <= turns; turn++)
            {
                game.Press(Keys.Z);
                game.Wait(250);
                for (int look = 1; look <= looks; look++)
                {
                    using (var frame = game.Capture())
                        foreach (var name in names)
                        {
                            var watch = System.Diagnostics.Stopwatch.StartNew();
                            bool targeted = Hud.IsTargeted(frame, name);
                            DevLog.Write("Ölüm", "Hedef denemesi " + turn + "/" + turns + " bakış " + look + "/" + looks + ": '" + name + "' " + (targeted ? "SEÇİLİ" : "seçili değil") + " eşleşme=" + Hud.LastTargetScore.ToString("0.00") + " (" + watch.ElapsedMilliseconds + " ms)");
                            if (targeted) return name;
                        }
                    if (look < looks) game.Wait(120);
                }
            }
            DevLog.Write("Ölüm", "Hedef bulunamadı: " + string.Join(", ", names));
            return null;
        }

        static double Distance(Point a, Point b)
        {
            double dx = a.X - b.X, dy = a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        Progress ReadAfterDeath(Progress before)
        {
            for (int i = 0; i < 10; i++)
            {
                game.Wait(500);
                double exp = ReadExp();
                if (Math.Abs(exp - before.Exp) <= 0.001) { DevLog.Write("Ölüm", "EXP henüz değişmedi (" + exp.ToString("0.00") + "), deneme " + (i + 1) + "/10"); continue; }
                Progress after = before.After(exp);
                after.Level = ReadLevel() ?? after.Level;
                return after;
            }
            throw new InvalidOperationException("Ölümden sonra EXP değişmedi.");
        }

        Match? DeathMessage(bool everywhere = false)
        {
            using (var frame = game.Capture()) return DeathMessage(frame, everywhere);
        }

        Match? DeathMessage(Bitmap frame, bool everywhere)
        {
            var middle = new Rectangle(frame.Width / 4, frame.Height / 5, frame.Width / 2, frame.Height * 3 / 5); // ekranın ortası: pencere merkeze tutunur
            return FindWindow(frame, "death", DeathHint, everywhere, middle);
        }

        /// <summary>Ölüm penceresi ekranın ortasında: kayıttaki başlık konumu, ekran merkezine göre (±150x80 px, ölçekli).</summary>
        static Rectangle DeathHint(Size frame, double[] scales)
        {
            Rectangle area = Rectangle.Empty;
            foreach (double s in scales)
            {
                // Pencere ekranın merkezine tutunur (çözünürlük değişince merkez kayar, boyut değişmez): merkeze göre ölçek s (arayüz ölçeği).
                int x = frame.Width / 2 + (int)Math.Round((Message.X - 960) * s);
                int y = frame.Height / 2 + (int)Math.Round((Message.Y - 540) * s);
                var box = new Rectangle(x - (int)(150 * s), y - (int)(80 * s), (int)(300 * s) + 1, (int)(160 * s) + 1);
                area = area.IsEmpty ? box : Rectangle.Union(area, box);
            }
            return area;
        }

        /// <summary>
        /// Doğma onayı. Onay düğmesine çok hızlı tıklanınca oyun tıklamayı algılamıyor ve döngü takılıyor:
        /// her denemede basılı tutma süresi uzatılır, pencerenin kapanması (olay) doğrulanır.
        /// Sonra dünya yüklenene kadar (konum yazısı iki okumada aynı) beklenir; sabit süre yok.
        /// </summary>
        void Respawn()
        {
            var message = DeathMessage(true);
            if (message == null) throw new InvalidOperationException("Ölüm penceresi bulunamadı.");
            var confirmAt = Layout.Map(Confirm, Message, message.Value);
            DevLog.Write("Ölüm", "Respawn: pencere=" + message.Value.At + " ölçek=" + message.Value.Scale.ToString("0.###") + " onay düğmesi=" + confirmAt);

            bool closed = false;
            for (int attempt = 1; attempt <= 4 && !closed; attempt++)
            {
                int hold = 150 + 150 * (attempt - 1);
                DevLog.Write("Ölüm", "Onay tıklaması " + attempt + "/4 (basılı tutma " + hold + " ms)");
                game.Click(confirmAt, hold);
                game.Park();
                // Pencere kapandı mı? İki ardışık yokluk (geçiş karartması tek karede yanıltmasın).
                int absent = 0;
                for (int i = 0; i < 16 && absent < 2; i++)
                {
                    game.Wait(250);
                    absent = DeathMessage() == null ? absent + 1 : 0;
                }
                closed = absent >= 2;
                if (!closed) DevLog.Write("Ölüm", "Onay tıklaması algılanmadı, ölüm penceresi hâlâ açık.");
            }
            if (!closed) throw new InvalidOperationException("Ölüm penceresi kapanmadı (onay düğmesine 4 kez tıklandı).");

            var watch = System.Diagnostics.Stopwatch.StartNew();
            Point? previous = null;
            while (true)
            {
                if (watch.Elapsed.TotalSeconds > 60) throw new InvalidOperationException("Doğduktan sonra oyun 60 sn içinde yüklenmedi (konum yazısı okunamıyor).");
                game.Wait(300);
                var p = ReadPosition();
                if (p.HasValue && previous.HasValue && p.Value == previous.Value) break;
                previous = p;
            }
            DevLog.Write("Ölüm", "Doğma tamam: konum=" + lastPos + ", yüklenme " + watch.Elapsed.TotalSeconds.ToString("0.0") + " sn");
        }

        // Preferred and fallback monster names
        static readonly string[] Preferred = { "Burning Skeleton" };
        static readonly string[] Fallback = { "Skeleton Champion" };
    }
}
