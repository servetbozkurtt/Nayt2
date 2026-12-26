using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Nayt1
{
    /// <summary>Ekran karesinden durum okuyan saf fonksiyonlar. Ölçüler 1920x1080 kayda göredir.</summary>
    public static class Vision
    {
        public const int IconSize = 36;

        /// <summary>Yuvanın iç kısmını keser ve kayıt boyutuna (36x36) getirir.</summary>
        public static Bitmap Icon(Bitmap frame, Point center, double scale = 1)
        {
            int size = (int)Math.Round(IconSize * scale);
            var source = new Rectangle(center.X - size / 2, center.Y - size / 2, size, size);
            if (source.Left < 0 || source.Top < 0 || source.Right > frame.Width || source.Bottom > frame.Height)
                throw new InvalidOperationException("Yuva kare dışında: merkez=" + center + " kesim=" + source + " kare=" + frame.Width + "x" + frame.Height
                    + " (pencere konumu/ölçek yanlış bulunmuş olabilir; pencere hareket ediyorsa bekleyin)");
            if (size == IconSize) return frame.Clone(source, PixelFormat.Format24bppRgb);
            return Resample(frame, source, new Size(IconSize, IconSize));
        }

        /// <summary>
        /// Görüntünün bir bölgesini verilen boyuta yüksek kaliteyle ölçekler (24 bit). Simge kesme, gösterge kesme
        /// ve şablon ölçekleme aynı ayarları kullandığı için tek yerde.
        /// </summary>
        public static Bitmap Resample(Image source, Rectangle sourceArea, Size size)
        {
            var result = new Bitmap(size.Width, size.Height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(result))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(source, new Rectangle(Point.Empty, size), sourceArea, GraphicsUnit.Pixel);
            }
            return result;
        }

        /// <summary>Boş yuva neredeyse düz ve koyudur; boş Magic Bag yuvasındaki silik gölge de buraya girer.</summary>
        public static bool IsEmpty(Bitmap icon)
        {
            byte[] p = Pixels(icon);
            int bright = 0;
            for (int i = 0; i < p.Length; i += 3)
                if (Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])) > 90) bright++;
            return bright < p.Length / 3 / 20;
        }

        /// <summary>İki simgenin ortalama piksel farkı (0 = aynı). Adet ve "+N" yazıları sayılmaz.
        /// Pencereler arasındaki 1-2 piksellik çizim kayması için en iyi hizalama alınır.</summary>
        public static double Difference(Bitmap a, Bitmap b)
        {
            const int shift = 2;
            byte[] p = Pixels(a), q = Pixels(b);
            double best = double.MaxValue;
            for (int dy = -shift; dy <= shift; dy++)
                for (int dx = -shift; dx <= shift; dx++)
                {
                    long sum = 0;
                    int n = 0;
                    for (int y = shift; y < IconSize - shift; y++)
                        for (int x = shift; x < IconSize - shift; x++)
                        {
                            bool countText = y >= IconSize - 11;
                            bool plusText = y < 11 && x < 16;
                            if (countText || plusText) continue;
                            int i = (y * IconSize + x) * 3, j = ((y + dy) * IconSize + x + dx) * 3;
                            sum += Math.Abs(p[i] - q[j]) + Math.Abs(p[i + 1] - q[j + 1]) + Math.Abs(p[i + 2] - q[j + 2]);
                            n += 3;
                        }
                    best = Math.Min(best, (double)sum / n);
                }
            return best;
        }

        /// <summary>Takılı Magic Bag renklidir; boş yuvadaki silik çanta gölgesi gridir.</summary>
        public static bool IsColorful(Bitmap icon)
        {
            byte[] p = Pixels(icon);
            int colored = 0;
            for (int i = 0; i < p.Length; i += 3)
                if (Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])) - Math.Min(p[i], Math.Min(p[i + 1], p[i + 2])) > 40) colored++;
            return colored > p.Length / 3 / 5;
        }

        public static bool SameItem(Bitmap a, Bitmap b)
        {
            return Difference(a, b) < 16; // ölçülen: aynı eşya <= 13.5, farklı eşya >= 18
        }

        /// <summary>Silah göstergesindeki kılıcın, hemen çevresine göre ne kadar kırmızı olduğu.</summary>
        /// <param name="crop">Indicator.Durability().Read sonucu (100x90).</param>
        public static double SwordRedness(Bitmap crop) { return WeaponRedness(crop); }

        /// <summary>
        /// Sol el: figürün sağ yanındaki kırmızı leke. Oradaki silahın biçimi (kılıç, balta, kalkan)
        /// bilinmediği için biçim aranmaz; kılıç kadar büyük bir kırmızı alan yeter. Gerçek kırık sol el karesiyle doğrulanmadı.
        /// </summary>
        public static double LeftWeaponRedness(Bitmap crop)
        {
            // Kırık rengi saf kırmızıdır (yeşil ve mavi eşit, az); kızıl toprakta yeşil maviden belirgin fazladır.
            Func<int, int, double> pure = (x, y) =>
            {
                Color c = crop.GetPixel(x, y);
                return c.R > 1.6 * c.G && c.G - c.B < 15 ? c.R - (c.G + c.B) / 2.0 : 0;
            };
            var red = new List<double>();
            int right = Math.Min(crop.Width, 105); // 105: oyunda ekranın kenarı
            double above = 0; int n = 0;           // figürün üst yanları: silahsız zemin (ekran bütünüyle kızardığında düşülür)
            for (int x = 71; x < right; x++)
            {
                for (int y = 26; y < 68; y++) red.Add(pure(x, y));
                for (int y = 2; y < 22; y++) { above += pure(x, y) + pure(x - 66, y); n += 2; }
            }
            red.Sort();
            const int blob = 150; // sağ el kılıcı ~200 piksel
            return red.Skip(red.Count - blob).Average() - 2 * above / n;
        }

        /// <summary>Silahın kırık sayıldığı kırmızılık. Ölçülen: kırık 100-130 (küçük ekranda, sönük evrede 37); yanıp sönen silah her saniye 0'ın altına iner.</summary>
        public const double BrokenRedness = 30;

        /// <summary>Gösterge kırpmasının genişliği: sağ el kılıcı (x 5-43) ile ayna sol el bölgesi (x 71-109) birlikte sığsın.</summary>
        public const int DurabilityWidth = 120;

        static double WeaponRedness(Bitmap crop)
        {
            double inside = 0, outside = 0;
            int ni = 0, no = 0;
            using (var mask = Finder.Template("sword", 1))
                for (int y = 0; y < mask.Height; y++)
                    for (int x = 0; x < mask.Width; x++)
                    {
                        // maske: beyaz = kılıç, gri = çevresi
                        int m = mask.GetPixel(x, y).R;
                        if (m < 60) continue;
                        if (x >= crop.Width) continue;
                        Color c = crop.GetPixel(x, y);
                        double red = c.R - (c.G + c.B) / 2.0;
                        if (m > 200) { inside += red; ni++; }
                        else { outside += red; no++; }
                    }
            return inside / ni - outside / no;
        }

        /// <summary>
        /// Yarı saydam kırmızı çanta simgesinin opaklığı (0..1). Gövde pikselleri, simgenin hemen
        /// dışındaki arka planla saf simge rengi arasında nereye düşüyor diye hesaplanır.
        /// </summary>
        /// <param name="frame">Indicator.Bag().Read sonucu (95x80).</param>
        public static double BagOpacity(Bitmap frame)
        {
            double[] back = Mean(frame,
                new Rectangle(7, 23, 8, 36), new Rectangle(80, 23, 8, 36), new Rectangle(23, 65, 48, 6));
            double[] body = Mean(frame,
                new Rectangle(23, 39, 14, 6), new Rectangle(57, 39, 14, 6),
                new Rectangle(23, 49, 14, 8), new Rectangle(57, 49, 14, 8));
            double[] icon = { 185, 35, 45 };
            double dot = 0, len = 0;
            for (int c = 0; c < 3; c++)
            {
                double d = icon[c] - back[c];
                dot += (body[c] - back[c]) * d;
                len += d * d;
            }
            return len < 1 ? 0 : dot / len;
        }

        static double[] Mean(Bitmap frame, params Rectangle[] areas)
        {
            var sum = new double[3];
            int n = 0;
            foreach (var area in areas)
                for (int y = area.Top; y < area.Bottom; y++)
                    for (int x = area.Left; x < area.Right; x++)
                    {
                        Color c = frame.GetPixel(x, y);
                        sum[0] += c.R; sum[1] += c.G; sum[2] += c.B;
                        n++;
                    }
            for (int i = 0; i < 3; i++) sum[i] /= n;
            return sum;
        }

        /// <summary>Görüntünün tamamının BGR baytları (satır başı dolgusuz: stride = genişlik*3).</summary>
        public static byte[] Pixels(Bitmap b) { return Pixels(b, new Rectangle(0, 0, b.Width, b.Height)); }

        /// <summary>Görüntünün bir bölgesinin BGR baytları (satır başı dolgusuz: stride = bölge genişliği*3).</summary>
        public static byte[] Pixels(Bitmap b, Rectangle area)
        {
            var data = b.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            var result = new byte[area.Width * area.Height * 3];
            try
            {
                for (int y = 0; y < area.Height; y++)
                    Marshal.Copy(data.Scan0 + y * data.Stride, result, y * area.Width * 3, area.Width * 3);
            }
            finally { b.UnlockBits(data); }
            return result;
        }

        public static string ToBase64(Bitmap b)
        {
            using (var ms = new MemoryStream())
            {
                b.Save(ms, ImageFormat.Png);
                return Convert.ToBase64String(ms.ToArray());
            }
        }

        public static Bitmap FromBase64(string s)
        {
            using (var ms = new MemoryStream(Convert.FromBase64String(s)))
            using (var b = new Bitmap(ms))
                return b.Clone(new Rectangle(0, 0, b.Width, b.Height), PixelFormat.Format24bppRgb);
        }
    }

    /// <summary>Opaklık yeterince uzun süre kesintisiz yüksekse çanta doludur; yanıp sönme araya düşük değer sokar.</summary>
    public class FullBagDetector
    {
        DateTime? since;

        public bool Update(double opacity, DateTime now, double threshold, double seconds)
        {
            if (opacity < threshold) since = null;
            else if (since == null) since = now;
            return since != null && (now - since.Value).TotalSeconds >= seconds;
        }

        public void Reset() { since = null; }
    }
}
