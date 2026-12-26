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
    /// Rakamlar Digits şablonlarıyla tanınır. Emin olamazsa null döner (çöpe atma yapılmaz).
    /// </summary>
    public static class Weight
    {
        /// <summary>Kutunun yazı bölgesi, envanter başlığına göre (1920x1080 kaydı: başlık 1665,94). 11 satır: 1. satır '/' üstü, 2-8 rakamlar.</summary>
        static readonly Rectangle Box = new Rectangle(1596, 362, 93, 11);
        const int Rows = 11;

        /// <summary>Son okuma/başarısızlık ayrıntısı (log için).</summary>
        public static string LastTrace = "";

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
            var ink = Digits.Ink(crop, new Rectangle(0, 0, w, Math.Min(Rows, crop.Height)), true);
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
                sb.Append(Classify(ink, digitLeft));
            }
            return sb.ToString();
        }

        /// <summary>digitLeft çevresindeki hücreyi rakam şablonlarıyla karşılaştırır; emin değilse '?'.</summary>
        static char Classify(float[,] ink, int digitLeft)
        {
            char best = '?'; double bestCost = double.MaxValue, bestMargin = 0;
            for (int shift = -2; shift <= 1; shift++) // yuvanın ilk mürekkepli sütunu hücrenin 0-2. sütunudur
            {
                double cost, margin;
                int digit = Digits.Best(ink, digitLeft + shift, 2, false, out cost, out margin);
                if (cost < bestCost) { bestCost = cost; bestMargin = margin; best = (char)('0' + digit); }
            }
            return bestCost <= 9 && bestMargin >= 2 ? best : '?';
        }
    }
}
