using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>Karakter uzun süre aynı yerdeyse ve EXP de artmıyorsa takılmıştır (yerinde canavar kesen karakterin EXP'si artar).</summary>
    public class StuckDetector
    {
        const double Still = 3; // birim; engele koşan karakter bu kadar titrer
        Point? anchor;
        double? lastExp;
        DateTime since;

        /// <summary>Okunamayan değer null verilir; konum hiç okunmadıysa takılmış sayılmaz.</summary>
        public bool Update(Point? position, double? exp, DateTime now, double seconds)
        {
            bool moved = position != null && (anchor == null || Walker.Distance(anchor.Value, position.Value) >= Still);
            bool earned = exp != null && lastExp != null && exp != lastExp;
            if (exp != null) lastExp = exp;
            if (moved) anchor = position;
            if (moved || earned) since = now;
            return anchor != null && (now - since).TotalSeconds >= seconds;
        }

        public void Reset() { anchor = null; lastExp = null; }
    }

    /// <summary>
    /// Karakteri haritadaki bir noktaya götüren TEK yer: Genie aktarımı, ölüm döngüsü ve Town konum okuması bunu kullanır.
    /// W basılı tutulur, A/D ile yürürken yön düzeltilir. Karakterin baktığı yön ekranda yazmaz: yürünen yolun konum yazısındaki
    /// değişiminden ölçülür; dönüşlerden sonra dönüş hızıyla tahmin edilip ilk düz yolda yeniden ölçülür.
    /// Çarpılan yerler Obstacles içinde hatırlanır; yol onların çevresinden çizilir.
    /// </summary>
    public class Walker
    {
        const double Arrived = 2.5;         // birim; konum tam sayı okunuyor, daha dar eşik etrafında dolandırır
        const int StepMs = 70, StuckMs = 900, BackMs = 900;

        // Oyunda ölçüldü (D tuşu saat yönü: haritada x doğu, y kuzey olduğundan eksi). Yürürken düzeltilir, sonraki yürüyüşlere kalır.
        static double learnedTurnRate = -0.066; // derece/ms

        /// <summary>Çarpılan yerler: her yürüyüş (ölüm döngüsü, Genie) aynı haritayı kullanır.</summary>
        public static readonly Obstacles Known = new Obstacles();
        const int MaxStuck = 25;
        // Hesapla çıkılamıyor demek: hiç kıpırdamadan bu kadar takılma ya da dar bir yerde (birkaç birim oynayarak) daha çok takılma.
        const int PinnedTries = 3, CornerTries = 6;
        const double Corner = 6; // birim

        /// <summary>Sıkışan karakteri başka yere taşıyan yol (ölüm döngüsünde Gate skilli); taşıdıysa true. null = yok.</summary>
        public Func<bool> Teleport;
        const int MaxTeleports = 3; // bir yürüyüşte

        readonly Action<Keys, bool> key;    // tuş, basılı mı
        readonly Action<int> wait;
        readonly Func<Point?> read;
        readonly Func<long> clock;
        readonly Action<string> log;
        readonly Action prepare = () => { }; // yürümeden önce: sohbet açıksa W/A/D oraya yazılırdı
        double turnRate = learnedTurnRate;
        double speed = 0.005;               // birim/ms

        public Walker(Game game, Action<string> log)
            : this((k, down) => { if (down) game.KeyDown(k); else game.KeyUp(k); }, game.Wait, () => ReadPosition(game), Clock(game), log) {
            prepare = () => Chat.Close(game);
            ClickGround = angle => game.Click(GroundPoint(game.Client().Size, angle), 80);
        }

        /// <summary>
        /// Fareyle yürüme: yere tıklanınca karakter oraya kendisi döner ve yürür, yani hangi yöne baktığını bilmek gerekmez.
        /// Parametre ekrandaki yöndür (0 = yukarı/ileri, 90 = sağ). null = fare yok (sınama).
        /// </summary>
        public Action<double> ClickGround;
        /// <summary>Ekranın yukarısı haritada hangi yön (derece). Kamera klavyeyle yürürken karakterin arkasına geçer; ilk tıklamada ölçülüp düzeltilir.</summary>
        static double cameraYaw = 90;

        /// <summary>Karakterin çevresinde, verilen yönde ~7 birim ötedeki yer noktası (oyunda ölçülen kamera açısıyla, yaklaşık).</summary>
        public static Point GroundPoint(Size client, double angle)
        {
            double a = angle * Math.PI / 180, radius = 7;
            if (Math.Cos(a) < 0) radius = Math.Min(radius, 3 / -Math.Cos(a)); // arkası ekranın altına, sohbetin üstüne taşmasın
            double depth = 11.4 + radius * Math.Cos(a), s = client.Height / 1080.0;
            return new Point((int)(client.Width / 2 + 940 * radius * Math.Sin(a) / depth * s), (int)((150 + 5500 / depth) * s));
        }

        /// <summary>
        /// İlk hareket: hedefe doğru yere tıklar; kıpırdamazsa öbür yönleri dener. Yürüyünce karakterin baktığı yönü (derece)
        /// döndürür, hiçbir yöne çıkılamazsa null.
        /// </summary>
        double? MouseMove(Point aim, Func<bool> stop)
        {
            double[] around = { 0, 45, -45, 90, -90, 135, -135, 180 };
            bool aimed = false; // kamera ölçüldükten sonra hedefe bir kez daha tıklandı
            for (int i = 0; i < around.Length; i++)
            {
                if (stop != null && stop()) return null;
                var from = Position();
                if (from == null) return null;
                double screen = Normalize(cameraYaw - Angle(from.Value, aim) + around[i]);
                ClickGround(screen);
                Point here = from.Value, last = here;
                long began = clock(), movedAt = began;
                while (clock() - movedAt < 600 && clock() - began < 2500)
                {
                    wait(StepMs);
                    here = read() ?? here;
                    if (here == last) continue;
                    last = here; movedAt = clock();
                    if (Distance(from.Value, here) >= 5) break;
                }
                double went = Distance(from.Value, here);
                if (went < 3)
                {
                    DevLog.Write("Yürüme", "Fareyle " + around[i] + "° yönü kapalı, konum=" + here);
                    continue;
                }
                double heading = Angle(from.Value, here), off = Normalize(Angle(here, aim) - heading);
                cameraYaw = Normalize(heading + screen);
                DevLog.Write("Yürüme", "Fareyle yüründü: " + from + " -> " + here + " yön=" + heading.ToString("0") + "° kamera=" + cameraYaw.ToString("0") + "° hedef sapması=" + off.ToString("0") + "°");
                if (Math.Abs(off) <= 40 || aimed || around[i] != 0) return heading;
                aimed = true; i = -1; // kamera sanılandan farklıymış: şimdi doğru yöne tıkla
            }
            return null;
        }

        /// <summary>Oyun arkadayken beklenen süre sayılmaz: yoksa duran karakter "engele takıldı" sanılırdı.</summary>
        static Func<long> Clock(Game game)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            return () => watch.ElapsedMilliseconds - game.PausedMs;
        }

        /// <summary>Oyunsuz sınama için: tuş, bekleme, konum ve saat dışarıdan verilir (tests/walker-sim.cs).</summary>
        public Walker(Action<Keys, bool> key, Action<int> wait, Func<Point?> read, Func<long> clock, Action<string> log)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            this.key = key; this.wait = wait; this.read = read; this.log = log;
            this.clock = clock ?? (() => watch.ElapsedMilliseconds);
        }

        /// <summary>Konum yazısı sol üstte: tam kare yerine yalnızca o köşe yakalanır (yürürken sık okunuyor).</summary>
        static Point? ReadPosition(Game game)
        {
            double s = UiSpace.Scale();
            using (var corner = game.Capture(new Rectangle(0, 0, (int)Math.Ceiling(260 * s), (int)Math.Ceiling(100 * s)))) return Hud.Position(corner);
        }

        /// <summary>Şu anki konum: art arda iki aynı okuma (karakter dururken). Okunamazsa null.</summary>
        public Point? Position()
        {
            Point? previous = null;
            for (int i = 0; i < 12; i++)
            {
                var p = read();
                if (p != null && p == previous) return p;
                previous = p;
                wait(100);
            }
            if (previous == null) DevLog.Write("Yürüme", "Konum okunamadı: " + Hud.LastPositionTrace);
            return previous;
        }

        public static double Distance(Point a, Point b) { return Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2)); }
        static double Angle(Point from, Point to) { return Math.Atan2(to.Y - from.Y, to.X - from.X) * 180 / Math.PI; }
        static double Normalize(double a) { while (a > 180) a -= 360; while (a <= -180) a += 360; return a; }

        /// <summary>Noktaya yürür; varınca true. stop: arada sırada bakılır, true dönerse yürüyüş bırakılır (ör. karakter öldü).</summary>
        public bool WalkTo(Point target, int timeoutMs, Func<bool> stop = null)
        {
            prepare();
            bool walking = false;
            Action<bool> walk = on => { if (on != walking) { key(Keys.W, on); walking = on; } };
            try { return Walk(target, timeoutMs, stop, walk); }
            finally { walk(false); }
        }

        /// <summary>Fareyle çıkıldıysa ölçülen yönü bildirir ve hedefe döner.</summary>
        double? StartWithMouse(ref Point here, Point target, Func<bool> stop)
        {
            if (ClickGround == null || Distance(here, target) <= 7) return null; // yakın hedefi tıklama aşar
            var heading = MouseMove(Known.Aim(here, target), stop);
            here = Position() ?? here;
            if (heading == null) return null;
            double error = Normalize(Angle(here, Known.Aim(here, target)) - heading.Value);
            if (Math.Abs(error) > 12) heading = Normalize(heading.Value + Turn(error) * turnRate);
            return heading;
        }

        bool Walk(Point target, int timeoutMs, Func<bool> stop, Action<bool> walk)
        {
            var first = Position();
            if (first == null) { log("Konum okunamadı: yürünemedi."); return false; }
            Point here = first.Value, movedFrom = here;
            long begin = clock(), movedAt = begin, stopAt = begin;
            double startDistance = Distance(here, target), closest = startDistance;
            double? heading = StartWithMouse(ref here, target, stop), before = null; // before: son dönüşlerden önce ölçülen yön
            movedFrom = here; movedAt = clock();
            Point aim = Known.Aim(here, target); // engel yoksa hedefin kendisi, varsa yoldaki ara nokta
            double nearest = Distance(here, aim);
            var blind = new List<Tuple<Point, double>>(); // yön bilinmeden takılınan yerler ve o ana kadarki dönüş (ms)
            double blindTurned = 0;
            var track = new List<Point>();  // son dönüşten beri düz yürünen yol: yön buradan ölçülür
            double turned = 0;              // before'dan beri D (+) / A (-) basılan ms
            int stuck = 0, unread = 0;
            int pinned = 0, cornered = 0, teleports = 0, escapes = 0; // üst üste takılma: aynı noktada / dar yerde
            Point pinnedAt = here, cornerAt = here; Action forget = null;
            DevLog.Write("Yürüme", here + " -> " + target + " uzaklık=" + startDistance.ToString("0") + " dönüş hızı=" + turnRate.ToString("0.000"));

            while (clock() - begin < timeoutMs)
            {
                double distance = Distance(here, target);
                if (distance <= Arrived)
                {
                    walk(false);
                    log("Noktaya varıldı: " + here.X + "," + here.Y + " (" + ((clock() - begin) / 1000.0).ToString("0.0") + " sn).");
                    return true;
                }
                if (stop != null && clock() - stopAt > 500)
                {
                    stopAt = clock();
                    if (stop()) { DevLog.Write("Yürüme", "Yürüyüş dışarıdan kesildi, konum=" + here); return false; }
                }

                walk(true);
                wait(StepMs);
                var next = read();
                if (next == null)
                {
                    if (++unread < 25) continue;
                    log("Konum okunamadı: yürüyüş bırakıldı."); DevLog.Write("Yürüme", Hud.LastPositionTrace);
                    return false;
                }
                unread = 0;
                if (Distance(here, next.Value) > 25)
                {
                    walk(false);
                    var again = Position(); // tek karelik yanlış okuma mı, gerçekten mi ışınlandı (ölüm/Town)
                    if (again == null || Distance(here, again.Value) > 25) { log("Konum birden değişti (" + here + " -> " + again + "): yürüyüş bırakıldı."); return false; }
                    next = again;
                }
                if (next.Value != here) Known.Passed(next.Value);
                here = next.Value;
                distance = Distance(here, target);
                if (distance > startDistance + 60) { log("Hedeften uzaklaşılıyor: yürüyüş bırakıldı."); return false; }
                if (track.Count == 0 || track[track.Count - 1] != here) track.Add(here);

                // Takılma: W basılı ama konum değişmiyor.
                if (Distance(movedFrom, here) >= 1.5)
                {
                    speed = Math.Max(0.002, Math.Min(0.02, speed * 0.8 + 0.2 * Distance(movedFrom, here) / Math.Max(1, clock() - movedAt)));
                    movedFrom = here; movedAt = clock();
                    if (distance < closest - 3) { closest = distance; stuck = 0; }
                }
                else if (clock() - movedAt > StuckMs)
                {
                    if (++stuck > MaxStuck) { log("Karakter ilerlemiyor (engel?): yürüyüş bırakıldı."); return false; }
                    walk(false);
                    if (cornered == 0 || Distance(here, cornerAt) >= Corner) { cornered = 0; cornerAt = here; forget = Known.Save(); }
                    if (Distance(here, pinnedAt) >= 1.5) { pinned = 0; pinnedAt = here; }
                    cornered++;
                    if (++pinned > PinnedTries || cornered > CornerTries)
                    {
                        // Sanılan yön yanlış: buradan öğrenilen engeller de yanlış. Işınlan ya da yönleri körlemesine dene, sonra bulunulan yerden yeni yol.
                        forget();
                        // Önce fare (hızlı), olmadıysa ya da yine sıkışıldıysa ışınlanma, o da yoksa klavyeyle bütün yönler.
                        double? facing = escapes == 0 ? StartWithMouse(ref here, target, stop) : null;
                        bool moved = facing == null && Teleport != null && teleports++ < MaxTeleports && Teleport();
                        if (moved) { here = Position() ?? here; facing = StartWithMouse(ref here, target, stop); }
                        else if (facing == null) Escape(6, escapes, 20000, stop);
                        escapes++;
                        here = Position() ?? here;
                        DevLog.Write("Yürüme", "Sıkışma " + pinnedAt + " -> " + here + (moved ? " (ışınlandı)" : "") + ": buradan yeni yol çiziliyor.");
                        startDistance = Math.Max(startDistance, Distance(here, target)); closest = Distance(here, target);
                        heading = facing; blind.Clear(); blindTurned = 0; pinned = 0; cornered = 0;
                        aim = Known.Aim(here, target);
                        before = null; turned = 0; track.Clear(); movedFrom = here; movedAt = clock(); nearest = Distance(here, aim);
                        continue;
                    }
                    double ms;
                    if (heading == null)
                    {
                        // Hangi yöne bakıldığı daha bilinmiyor: önce geri, sonra çeyrek çeyrek dön; yürüyebilince engelin yönü geriye doğru hesaplanır.
                        blind.Add(Tuple.Create(here, blindTurned));
                        ms = Turn(blind.Count == 1 ? 180 : 90); // geldiği yön neredeyse hep açıktır
                        blindTurned += ms;
                    }
                    else
                    {
                        Known.Add(here, heading.Value);
                        here = BackOff() ?? here; // duvara yapışıkken çapraz yönler de takılıyor
                        aim = Known.Aim(here, target);
                        ms = Turn(Normalize(Angle(here, aim) - heading.Value));
                        heading = Normalize(heading.Value + ms * turnRate);
                    }
                    DevLog.Write("Yürüme", "Takıldı (" + stuck + ") " + here + ": " + (heading == null ? "yön bilinmiyor, dönülüyor" : "engel öğrenildi (toplam " + Known.Count + "), " + aim + " üzerinden dolaşılıyor") + ", dönüş=" + ms.ToString("0") + " ms");
                    before = null; turned = 0; track.Clear(); movedFrom = here; movedAt = clock(); nearest = Distance(here, aim);
                    continue;
                }

                // Yönü düz yürünen yoldan ölç.
                bool measured = false;
                double straight = track.Count == 0 ? 0 : Distance(track[0], here);
                if (straight >= 4)
                {
                    double angle = Angle(track[0], here);
                    if (before != null && Math.Abs(turned) >= 400 && straight >= 5)
                    {
                        double rate = Normalize(angle - before.Value) / turned;
                        if (rate < -0.03 && rate > -0.15) { turnRate = turnRate * 0.7 + rate * 0.3; learnedTurnRate = turnRate; }
                        before = null; turned = 0;
                    }
                    heading = angle; measured = true; cameraYaw = angle;
                    foreach (var hit in blind) Known.Add(hit.Item1, Normalize(angle - (blindTurned - hit.Item2) * turnRate));
                    blind.Clear();
                    while (track.Count > 2 && Distance(track[1], here) >= 8) track.RemoveAt(0);
                }
                var goal = Known.Aim(here, target);
                if (goal != aim) { aim = goal; nearest = Distance(here, aim); }
                double left = Distance(here, aim);
                nearest = Math.Min(nearest, left);
                bool passing = left > nearest + 1.5; // noktanın yanından geçildi
                if (heading == null || (!measured && !passing)) continue;

                double error = Normalize(Angle(here, aim) - heading.Value);
                double miss = left * Math.Sin(Math.Min(90, Math.Abs(error)) * Math.PI / 180);
                if (Math.Abs(error) < 60 && miss < 1.5) continue; // bu yönde gidince noktaya yeterince yakın geçilir

                // Yürürken dönmek yay çizdirir; hedef yayın içinde kalıyorsa ya da ters yöndeyse durup dön.
                double radius = speed / Math.Max(0.03, Math.Abs(turnRate)) * 180 / Math.PI;
                bool inPlace = Math.Abs(error) > 70 || left < 2.5 * radius;
                if (inPlace) walk(false);
                if (before == null) { before = heading; turned = 0; }
                double pressed = Turn(error);
                turned += pressed;
                heading = Normalize(heading.Value + pressed * turnRate);
                DevLog.Write("Yürüme", here + " uzaklık=" + distance.ToString("0") + (aim == target ? "" : " ara nokta=" + aim) + " sapma=" + error.ToString("0") + "° dönüş=" + pressed.ToString("0") + " ms" + (inPlace ? " (durarak)" : "") + " hız=" + (speed * 1000).ToString("0.0") + "/sn dönüş hızı=" + turnRate.ToString("0.000"));
                here = read() ?? here;
                track.Clear(); movedFrom = here; movedAt = clock(); nearest = Distance(here, aim);
            }
            log("Noktaya " + timeoutMs / 1000 + " sn içinde varılamadı (kalan " + Distance(here, target).ToString("0") + " birim).");
            return false;
        }

        /// <summary>
        /// Takılan karakteri kurtarır: geri çekilir, sonra yönleri sırayla dener; bulunduğu yerden "away" birim uzaklaşınca true.
        /// Bakılan yön bilinmesi gerekmez. firstTry: aynı yerde yeniden takılındıysa başka yönden başlansın.
        /// </summary>
        public bool Escape(double away, int firstTry, int timeoutMs = 30000, Func<bool> stop = null)
        {
            prepare();
            var start = Position();
            if (start == null) { log("Konum okunamadı: kurtarma yapılamadı."); return false; }
            long begin = clock();
            // Takıldığı andaki yöne göre açılar: geldiği yön neredeyse hep açıktır, sonra yanlar.
            double[] angles = { 180, 90, -90, 135, -135, 45, -45, 0 };
            double facing = 0;
            Point here = start.Value;
            for (int i = 0; clock() - begin < timeoutMs; i++)
            {
                if (stop != null && stop()) return false;
                here = BackOff() ?? here;
                double wanted = angles[(firstTry + i) % angles.Length];
                double turn = Normalize(wanted - facing);
                if (Math.Abs(turn) > 1) facing = Normalize(facing + Turn(turn) * turnRate);
                long movedAt = clock(); Point movedFrom = here;
                key(Keys.W, true);
                try
                {
                    while (clock() - movedAt < StuckMs && clock() - begin < timeoutMs)
                    {
                        wait(StepMs);
                        here = read() ?? here;
                        if (Distance(start.Value, here) >= away)
                        {
                            log("Takılma çözüldü: " + start.Value.X + "," + start.Value.Y + " -> " + here.X + "," + here.Y + " (" + ((clock() - begin) / 1000.0).ToString("0.0") + " sn).");
                            return true;
                        }
                        if (Distance(movedFrom, here) >= 1.5) { movedFrom = here; movedAt = clock(); }
                    }
                }
                finally { key(Keys.W, false); }
                DevLog.Write("Yürüme", "Kurtarma: " + wanted + "° yönü kapalı, konum=" + here);
            }
            log("Takılma çözülemedi: " + start.Value.X + "," + start.Value.Y + " çevresinden çıkılamadı.");
            return false;
        }

        /// <summary>S ile bir iki adım geri çekilir (oyunda geri yürüme ~1,5 birim/sn).</summary>
        Point? BackOff()
        {
            key(Keys.S, true);
            try { wait(BackMs); }
            finally { key(Keys.S, false); }
            wait(60);
            return read();
        }

        /// <summary>Verilen açı kadar döner (derece, + = sola); basılan süreyi döndürür (D = +, A = -).</summary>
        double Turn(double degrees)
        {
            double ms = degrees / turnRate;
            var button = ms > 0 ? Keys.D : Keys.A;
            key(button, true);
            try { wait((int)Math.Max(30, Math.Min(3000, Math.Abs(ms)))); }
            finally { key(button, false); }
            return Math.Sign(ms) * Math.Max(30, Math.Min(3000, Math.Abs(ms)));
        }
    }
}
