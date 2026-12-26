using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nayt1
{
    public enum GenieState { Unknown, Running, Stopped }

    /// <summary>
    /// Ekrandaki "Knight Genie" paneli. Panel oyuncuya göre farklı yerde olabildiği için adından (şablon) bulunur; düğmedeki
    /// simge durumu verir: turuncu kare = çalışıyor (basınca durur), üçgen = durmuş (basınca başlar).
    /// </summary>
    public class GeniePanel
    {
        /// <summary>Panel adı şablonunun sol üstüne göre başlat/durdur simgesinin merkezi (1080p ölçüsü).</summary>
        static readonly Size ButtonOffset = new Size(99, 7);
        readonly Game game;
        Match? found;

        public GeniePanel(Game game) { this.game = game; }

        public GenieState Read()
        {
            using (var frame = game.Capture()) return Read(frame);
        }

        public GenieState Read(Bitmap frame)
        {
            var scales = Finder.Scales(frame.Size);
            Match? match = found == null ? null : Finder.Window(frame, "genie", new[] { found.Value.Scale }, found.Value.At);
            if (match == null)
                match = Finder.Window(frame, "genie", scales, null, new Rectangle(frame.Width / 3, 0, frame.Width * 2 / 3, frame.Height / 3));
            // Panel taşınabilir: her zamanki bölgede (sağ üst) yoksa tüm ekranda ara (yavaş, yalnızca o durumda).
            if (match == null)
                match = Finder.Window(frame, "genie", scales, null, new Rectangle(Point.Empty, frame.Size));
            found = match;
            return match == null ? GenieState.Unknown : StateAt(frame, Button());
        }

        Point Button()
        {
            double s = found.Value.Scale;
            return new Point(found.Value.At.X + (int)Math.Round(ButtonOffset.Width * s), found.Value.At.Y + (int)Math.Round(ButtonOffset.Height * s));
        }

        /// <summary>Simgenin altın/turuncu pikselleri kendi kutusunu dolduruyorsa kare, yarım dolduruyorsa üçgendir.</summary>
        static GenieState StateAt(Bitmap frame, Point center)
        {
            var area = new Rectangle(center.X - 11, center.Y - 9, 23, 19);
            area.Intersect(new Rectangle(Point.Empty, frame.Size));
            if (area.Width < 10 || area.Height < 10) return GenieState.Unknown;
            var px = Vision.Pixels(frame, area);
            int left = 99, top = 99, right = -1, bottom = -1, n = 0;
            var row = new int[area.Height];
            for (int y = 0; y < area.Height; y++)
                for (int x = 0; x < area.Width; x++)
                {
                    int i = (y * area.Width + x) * 3;
                    if (!(px[i + 2] > 130 && px[i + 1] > 60 && px[i + 2] - px[i] > 70)) continue;
                    n++; row[y]++;
                    left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
            if (n < 20) return GenieState.Unknown;
            double fill = n / (double)((right - left + 1) * (bottom - top + 1));
            DevLog.Write("Genie", "Düğme simgesi: merkez=" + center + " piksel=" + n + " doluluk=" + fill.ToString("0.00"));
            return fill >= 0.8 ? GenieState.Running : fill <= 0.72 ? GenieState.Stopped : GenieState.Unknown;
        }

        /// <summary>Paneldeki aşağı oka basar (ayar penceresini açar). Panel görünmüyorsa false.</summary>
        public bool OpenSettings()
        {
            if (Read() == GenieState.Unknown || found == null) return false;
            double s = found.Value.Scale;
            game.Click(new Point(found.Value.At.X + (int)Math.Round(138 * s), found.Value.At.Y + (int)Math.Round(7 * s)));
            return true;
        }

        /// <summary>Genie'yi istenen duruma getirir: düğmeye basar, simgenin değiştiğini görene kadar bekler.</summary>
        public bool Set(GenieState wanted, int attempts)
        {
            for (int attempt = 1; attempt <= attempts; attempt++)
            {
                var state = Read();
                if (state == wanted) return true;
                if (state == GenieState.Unknown) { game.Wait(500); continue; } // körlemesine basma: ters duruma geçirebilir
                DevLog.Write("Genie", "Şu an " + state + ", istenen " + wanted + ": düğmeye basılıyor (deneme " + attempt + "/" + attempts + ")");
                game.Click(Button());
                game.Park();
                for (int i = 0; i < 10; i++)
                {
                    game.Wait(250);
                    if (Read() == wanted) return true;
                }
            }
            return false;
        }
    }

    /// <summary>
    /// "Knight Genie" ayar penceresindeki Attack mode anahtarı. Genie çalışırken Off yapılınca karakter saldırmayı ve koşmayı
    /// bırakır; Genie durmadığı için yeniden başlatma beklemesi (65 sn) gerekmez. Pencere paneldeki aşağı okla açılır.
    /// </summary>
    public class GenieAttack
    {
        // "Knight Genie" pencere başlığı şablonunun (genie_window) sol üstüne göre noktalar.
        static readonly Size Tab = new Size(-25, 63), On = new Size(-81, 127), Off = new Size(-9, 127), CloseButton = new Size(225, -1), Label = new Size(-109, 90);

        readonly Game game;
        readonly GeniePanel panel;

        public GenieAttack(Game game, GeniePanel panel) { this.game = game; this.panel = panel; }

        static Point At(Match window, Size offset)
        {
            return new Point(window.At.X + (int)Math.Round(offset.Width * window.Scale), window.At.Y + (int)Math.Round(offset.Height * window.Scale));
        }

        static Match? Window(Bitmap frame)
        {
            var scales = Finder.Scales(frame.Size);
            // Genelde ekranın ortasında açılır; taşınmışsa tüm ekranda aranır (yavaş).
            return Finder.Window(frame, "genie_window", scales, null, new Rectangle(frame.Width / 4, frame.Height / 6, frame.Width / 2, frame.Height / 4));
        }

        /// <summary>Attack sekmesi açıksa anahtarın durumu (true = On); başka sekmedeyse ya da okunamazsa null.</summary>
        public static bool? Mode(Bitmap frame, Match window)
        {
            if (Finder.Window(frame, "genie_attack", new[] { window.Scale }, At(window, Label)) == null) return null;
            int on = Lit(frame, At(window, On), window.Scale), off = Lit(frame, At(window, Off), window.Scale);
            if (Math.Max(on, off) < 60 || Math.Abs(on - off) < 40) return null;
            return on > off;
        }

        /// <summary>Düğme kutusundaki camgöbeği (seçili) piksel sayısı.</summary>
        static int Lit(Bitmap frame, Point center, double scale)
        {
            int rx = (int)(30 * scale), ry = (int)(8 * scale);
            var area = Rectangle.Intersect(new Rectangle(center.X - rx, center.Y - ry, rx * 2, ry * 2), new Rectangle(Point.Empty, frame.Size));
            if (area.Width < 10 || area.Height < 5) return 0;
            var px = Vision.Pixels(frame, area);
            int n = 0;
            for (int i = 0; i + 2 < px.Length; i += 3) if (px[i] > 60 && px[i] > px[i + 2] + 25 && px[i + 1] > px[i + 2] + 25) n++;
            return n;
        }

        /// <summary>Pencereyi açar, Attack sekmesinde anahtarı istenen duruma getirir, doğrular ve pencereyi kapatır.</summary>
        public bool Set(bool on)
        {
            bool done = false;
            for (int attempt = 1; attempt <= 12 && !done; attempt++)
            {
                Match? window; bool? mode = null;
                using (var frame = game.Capture())
                {
                    window = Window(frame);
                    if (window != null) mode = Mode(frame, window.Value);
                }
                DevLog.Write("Genie", "Attack mode " + (on ? "On" : "Off") + " yapılıyor (" + attempt + "/12): pencere=" + (window == null ? "kapalı" : "açık") + " anahtar=" + (mode == null ? "Attack sekmesi görünmüyor" : mode.Value ? "On" : "Off"));
                if (window == null)
                {
                    if (!panel.OpenSettings()) { game.Wait(500); continue; }
                }
                else if (mode == null) game.Click(At(window.Value, Tab));
                else if (mode.Value != on) game.Click(At(window.Value, on ? On : Off));
                else { done = true; break; }
                game.Park();
                game.Wait(250);
            }
            return Close() && done;
        }

        bool Close()
        {
            for (int i = 0; i < 4; i++)
            {
                Match? window;
                using (var frame = game.Capture()) window = Window(frame);
                if (window == null) return true;
                game.Click(At(window.Value, CloseButton));
                game.Park();
                game.Wait(250);
            }
            DevLog.Write("Genie", "Ayar penceresi kapanmadı.");
            return false;
        }
    }

    /// <summary>
    /// Aktarımı Genie ile uyumlu yapar: Genie koşup skill basarken VIP penceresi açılmaz ya da hemen kapanır. Genie durdurulmaz;
    /// Attack mode Off yapılır, istenirse belirlenen noktaya yürünür, aktarım yapılır, Attack mode yeniden On yapılır.
    /// HP/MP pot ve heal kullanıcının Skill / Pot sekmesindeki ayarıyla çalışır; burada tuş basılmaz.
    /// </summary>
    public static class GenieCycle
    {
        const int WalkMs = 60000;

        /// <param name="transfer">Aktarım. true dönerse karakter Town'a gitti: Genie durdurulur.</param>
        /// <returns>Aktarım yapıldıysa true; Attack mode kapatılamadığı için yapılmadıysa false.</returns>
        public static bool Run(Game game, Profile profile, Action<string> log, Func<bool> transfer)
        {
            var panel = new GeniePanel(game);
            var state = panel.Read();
            if (state != GenieState.Running)
            {
                log(state == GenieState.Stopped ? "Genie çalışmıyor: Attack ayarına dokunmadan aktarılıyor."
                    : "Genie paneli ekranda bulunamadı: aktarım Genie'ye dokunmadan yapılıyor.");
                transfer();
                return true;
            }
            var attack = new GenieAttack(game, panel);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            bool town = false, finished = false;
            try
            {
                if (!attack.Set(false)) { log("Genie Attack kapatılamadı: iş yapılmadı."); attack.Set(true); finished = true; return false; }
                log("Genie Attack kapatıldı.");
                if (profile.GenieX > 0 && profile.GenieY > 0)
                {
                    game.Wait(400); // başlamış vuruş bitsin
                    if (!new Walker(game, log).WalkTo(new Point(profile.GenieX, profile.GenieY), WalkMs)) log("Aktarım bulunulan yerde yapılıyor.");
                }
                try { town = transfer(); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { DevLog.Error("Genie", ex); log("Aktarım hata verdi (" + ex.Message + "); Genie Attack yine de açılacak."); }

                if (town && !panel.Set(GenieState.Stopped, 3)) log("Karakter Town'da ama Genie durdurulamadı: elle durdurun.");
                finished = true;
                if (attack.Set(true)) log("Genie Attack açıldı (toplam " + (watch.ElapsedMilliseconds / 1000.0).ToString("0") + " sn)" + (town ? "; karakter Town'da, Genie durduruldu." : "."));
                else log("DİKKAT: Genie Attack açılamadı, ayar penceresinden elle On yapın.");
                return true;
            }
            finally
            {
                if (!finished) log("DİKKAT: iş yarıda kesildi, Genie Attack Off kalmış olabilir: ayar penceresinden On yapın.");
            }
        }
    }
}
