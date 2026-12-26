using System;
using System.Drawing;

namespace Nayt1
{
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
}
