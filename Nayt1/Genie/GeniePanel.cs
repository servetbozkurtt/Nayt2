using System;
using System.Drawing;

namespace Nayt1
{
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
}
