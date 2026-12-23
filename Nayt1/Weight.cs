using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Nayt1
{
    /// <summary>
    /// Envanterdeki "Weight 689.0/2435.0" yazısını okur: soldaki değer üstümüzdeki eşyaların ağırlığı, sağdaki kapasite.
    /// Yazı küçük (6x7 piksel rakamlar), koyu kutuda açık renk; arayüz ölçeklenmediği için sabit boyutlu şablonlarla okunur.
    /// Rakam şablonları 1080p oyun karesinden alındı (1 ve 7 ve '.' dışındakiler gerçek kareden; 1/7 elle çizildi: okuma tutmazsa
    /// debug_weight.png ve log'daki ham satırlar gönderilince düzeltilir). Emin olamazsa null döner (çöpe atma yapılmaz).
    /// </summary>
    public static class Weight
    {
        /// <summary>Kutunun yazı bölgesi, envanter başlığına göre (1920x1080 kaydı: başlık 1665,94). 11 satır: 1. satır '/' üstü, 2-8 rakamlar.</summary>
        static readonly Rectangle Box = new Rectangle(1596, 362, 93, 11);
        const int Rows = 11;

        /// <summary>Son okuma/başarısızlık ayrıntısı (log için).</summary>
        public static string LastTrace = "";

        static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            { '0', new[] { ".####.", ".#..##", "##...#", "##...#", "##...#", ".#..##", ".####." } },
            { '1', new[] { "..##..", ".###..", "..##..", "..##..", "..##..", "..##..", ".####." } },
            { '2', new[] { ".####.", "##..##", "....##", "...##.", "..##..", ".##...", "######" } },
            { '3', new[] { ".####.", "#...##", "....##", "..###.", "....##", "#...##", "#####." } },
            { '4', new[] { "...##.", "..###.", ".##.#.", "##..#.", "######", "....#.", "....#." } },
            { '5', new[] { ".#####", ".#....", ".####.", "....##", ".....#", "##..##", "#####." } },
            { '6', new[] { "..###.", ".##...", "##....", "######", "##...#", ".#...#", ".####." } },
            { '7', new[] { ".#####", "....##", "...##.", "...#..", "..##..", "..#...", ".##..." } },
            { '8', new[] { ".####.", "##..##", ".#..##", ".####.", "##...#", "##..##", ".####." } },
            { '9', new[] { ".####.", "##..##", "##...#", ".#####", "....##", "....#.", ".###.." } },
        };

        /// <summary>Envanter açıkken karedeki ağırlığı okur. Okunamazsa false.</summary>
        public static bool TryRead(Bitmap frame, Match inventory, out double current, out double capacity)
        {
            current = capacity = 0;
            double s = inventory.Scale;
            var area = new Rectangle(
                inventory.At.X + (int)Math.Round((Box.X - Layout.InventoryTitle.X) * s),
                inventory.At.Y + (int)Math.Round((Box.Y - Layout.InventoryTitle.Y) * s),
                (int)Math.Round(Box.Width * s), (int)Math.Round(Box.Height * s));
            if (area.X < 0 || area.Y < 0 || area.Right > frame.Width || area.Bottom > frame.Height) { LastTrace = "ağırlık bölgesi kare dışında " + area; return false; }
            using (var crop = Vision.Resample(frame, area, Box.Size))
                return TryParse(crop, out current, out capacity);
        }

        /// <summary>93x11 boyutundaki ağırlık kırpmasını çözer.</summary>
        public static bool TryParse(Bitmap crop, out double current, out double capacity)
        {
            current = capacity = 0;
            string text = Decode(crop);
            LastTrace = "ham='" + text + "'";
            var parts = text.Split('/');
            if (parts.Length != 2
                || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out current)
                || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out capacity)
                || capacity <= 0 || current < 0 || current > capacity * 1.5)
            {
                current = capacity = 0;
                return false;
            }
            return true;
        }

        static bool Ink(byte[] px, int stride, int x, int y)
        {
            int i = (y * stride + x) * 3;
            return Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])) > 110;
        }

        /// <summary>Kırpmadaki yazıyı karakter karakter okur; tanınmayan karakter '?' olur.</summary>
        static string Decode(Bitmap crop)
        {
            int w = crop.Width;
            var px = Vision.Pixels(crop, new Rectangle(0, 0, w, Math.Min(Rows, crop.Height)));
            bool[] column = new bool[w];
            for (int x = 0; x < w; x++)
                for (int y = 0; y < Rows; y++)
                    if (Ink(px, w, x, y)) { column[x] = true; break; }

            var sb = new StringBuilder();
            for (int x = 0; x < w; x++)
            {
                if (!column[x]) continue;
                int start = x;
                while (x < w && column[x]) x++;
                int end = x - 1, width = end - start + 1;
                bool top = false, bottom = false; // satır 1 ve 9: yalnızca '/' (rakamlar 2-8 satırlarında)
                for (int c = start; c <= end; c++) { if (Ink(px, w, c, 1) || Ink(px, w, c, 0)) top = true; if (Ink(px, w, c, 9) || Ink(px, w, c, 10)) bottom = true; }
                bool slash = top || bottom;

                if (width <= 3 && !slash) { sb.Append('.'); continue; }
                if (slash && width <= 5) { sb.Append('/'); continue; }
                if (slash) sb.Append('/'); // '/' ile bir sonraki rakam birleşik (eğik çizgi sağdaki rakamla bitişik)
                int digitLeft = slash ? Math.Max(start, end - 5) : start; // birleşikte rakam sağdaki 6 sütun
                sb.Append(Classify(px, w, digitLeft));
            }
            return sb.ToString();
        }

        /// <summary>digitLeft sütunundan başlayan 6x7 pencereyi şablonlarla karşılaştırır; en yakın rakam, çok farklıysa '?'.</summary>
        static char Classify(byte[] px, int stride, int digitLeft)
        {
            char best = '?'; int bestCost = int.MaxValue;
            foreach (var g in Glyphs)
            {
                int cost = 0;
                for (int r = 0; r < 7; r++)
                    for (int c = 0; c < 6; c++)
                    {
                        int x = digitLeft + c;
                        bool ink = x < stride && Ink(px, stride, x, r + 2);
                        if (ink != (g.Value[r][c] == '#')) cost++;
                    }
                if (cost < bestCost) { bestCost = cost; best = g.Key; }
            }
            return bestCost <= 9 ? best : '?';
        }
    }
}
