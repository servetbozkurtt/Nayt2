using System;
using System.Drawing;

namespace Nayt1
{
    /// <summary>
    /// Sağ kenardaki yarı saydam göstergeyi (çanta veya şövalye) bulur ve konumunu hatırlar.
    /// Read, göstergenin çevresini kayıttaki boyutta döndürür; gösterge hiç görülmediyse null.
    /// </summary>
    public class Indicator
    {
        readonly string template;
        readonly Size crop;
        readonly Point offset;
        readonly bool redness;
        readonly double minScore;

        Size screen;
        Match? found;
        int lastSearch;

        Indicator(string template, Size crop, Point offset, bool redness, double minScore)
        {
            this.template = template;
            this.crop = crop;
            this.offset = offset;
            this.redness = redness;
            this.minScore = minScore;
        }

        public static Indicator Bag() { return new Indicator("bag", new Size(95, 80), new Point(18, 17), true, 0.65); }
        public static Indicator Durability() { return new Indicator("figure", new Size(Vision.DurabilityWidth, 90), new Point(40, 6), false, 0.65); }

        public Bitmap Read(Bitmap frame)
        {
            if (screen != frame.Size) { screen = frame.Size; found = null; lastSearch = 0; }

            bool stillThere = false;
            if (found != null)
            {
                var near = new Rectangle(found.Value.At.X - 2, found.Value.At.Y - 2, 5, 5);
                stillThere = Finder.Shape(frame, template, found.Value.Scale, near, redness).Score >= minScore;
            }
            // Tam arama pahalı: hiç bulunmadıysa saniyede bir, bilinen yerde görünmüyorsa 5 sn'de bir.
            // Bilinen yer korunur; yanıp sönerken boş kare ölçülür.
            int wait = found == null ? 1000 : 5000;
            bool due = lastSearch == 0 || unchecked(Environment.TickCount - lastSearch) >= wait;
            if (!stillThere && due)
            {
                lastSearch = Environment.TickCount | 1;
                foreach (double s in Finder.Scales(frame.Size))
                {
                    int left = frame.Width - (int)(180 * s);
                    var area = new Rectangle(left, frame.Height / 4, frame.Width - left, frame.Height * 3 / 4);
                    var match = Finder.Shape(frame, template, s, area, redness);
                    if (match.Score >= minScore) { found = match; break; }
                }
            }
            if (found == null) return null;

            double scale = found.Value.Scale;
            var source = new Rectangle(
                found.Value.At.X - (int)Math.Round(offset.X * scale), found.Value.At.Y - (int)Math.Round(offset.Y * scale),
                (int)Math.Round(crop.Width * scale), (int)Math.Round(crop.Height * scale));
            return Vision.Resample(frame, source, crop);
        }
    }
}
