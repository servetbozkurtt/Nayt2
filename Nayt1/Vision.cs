using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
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

        /// <summary>İpucu kutusundaki kırmızı kısıt satırının türü.</summary>
        public enum Restriction
        {
            /// <summary>Kırmızı kısıt satırı yok.</summary>
            None,
            /// <summary>"Cannot be traded or sold": alınıp satılamaz ama depolanabilir.</summary>
            TradeOnly,
            /// <summary>"Cannot be traded, sold or stored": depolanamaz; yalnızca Magic Bag'e taşınabilir.</summary>
            CannotStore
        }

        /// <summary>
        /// İpucu kutusundaki kırmızı kısıt satırını okur. Satır, koyu yarı saydam panel üzerinde ince çizgili soluk
        /// kırmızı (somon) yazıdır: kırmızımsı pikselin yanında koyu boşluk vardır. Oyun sahnesindeki dolgun kırmızı
        /// yüzeyler (flama, kumaş) bu yüzden elenir. İki satır türü yazı uzunluğundan ayrılır:
        /// "traded or sold" (~155 px) ve "traded, sold or stored" (~205 px), 1920x1080 kaydında.
        /// </summary>
        /// <param name="frame">Tüm oyun karesi.</param>
        /// <param name="region">Aranacak bölge (kare koordinatı).</param>
        /// <param name="scale">Arayüz ölçeği.</param>
        /// <param name="pixels">En iyi şeridin yazı-benzeri kırmızı piksel sayısı (teşhis).</param>
        /// <param name="extent">O şeridin yatay yayılımı (%3-%97 yüzdelik), piksel (teşhis).</param>
        public static Restriction ReadRestriction(Bitmap frame, Rectangle region, double scale, out int pixels, out int extent)
        {
            region.Intersect(new Rectangle(0, 0, frame.Width, frame.Height));
            pixels = 0; extent = 0;
            if (region.Width < 20 || region.Height < 10) return Restriction.None;

            int w = region.Width, h = region.Height;
            var px = Pixels(frame, region);

            Func<int, int, bool> red = (x, y) =>
            {
                int i = (y * w + x) * 3, b = px[i], g = px[i + 1], r = px[i + 2];
                return r >= 170 && g <= 135 && b <= 135 && r - g >= 70 && r - b >= 70;
            };
            Func<int, int, bool> dark = (x, y) =>
            {
                int i = (y * w + x) * 3;
                return Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])) < 85;
            };

            int gap = Math.Max(2, (int)Math.Round(4 * scale));
            var textLike = new bool[w * h];
            var count = new int[h];
            for (int y = 0; y < h; y++)
                for (int x = gap; x < w - gap; x++)
                {
                    if (!red(x, y)) continue;
                    // ince yazı: iki yandan birinde (gap piksel) koyu boşluk var; dolgun kırmızı yüzey değil
                    if (!dark(x - gap, y) && !dark(x + gap, y)) continue;
                    textLike[y * w + x] = true;
                    count[y]++;
                }

            int band = Math.Max(6, (int)Math.Round(14 * scale));
            int bestY = -1;
            for (int y = 0; y + band <= h; y++)
            {
                int sum = 0;
                for (int k = y; k < y + band; k++) sum += count[k];
                if (sum > pixels) { pixels = sum; bestY = y; }
            }
            if (bestY < 0) return Restriction.None;

            var xs = new System.Collections.Generic.List<int>();
            for (int y = bestY; y < bestY + band; y++)
                for (int x = 0; x < w; x++)
                    if (textLike[y * w + x]) xs.Add(x);
            xs.Sort();
            extent = xs.Count == 0 ? 0 : xs[(int)(xs.Count * 0.97) >= xs.Count ? xs.Count - 1 : (int)(xs.Count * 0.97)] - xs[(int)(xs.Count * 0.03)];

            if (pixels < MinRestrictionPixels * scale * scale || extent < MinTradeOnlyWidth * scale) return Restriction.None;
            return extent >= MinCannotStoreWidth * scale ? Restriction.CannotStore : Restriction.TradeOnly;
        }

        // Gerçek kısıt satırları 278-383 kırmızı piksel verdi; ekrandaki kırmızı süsler/kenarlıklar 52-66 (kayıt 165111, 12 eşya ölçümü).
        public static int MinRestrictionPixels = 150;
        public static int MinTradeOnlyWidth = 120;
        public static int MinCannotStoreWidth = 160;

        public static bool SameItem(Bitmap a, Bitmap b)
        {
            return Difference(a, b) < 16; // ölçülen: aynı eşya <= 13.5, farklı eşya >= 18
        }

        /// <summary>Silah göstergesindeki kılıcın, hemen çevresine göre ne kadar kırmızı olduğu.</summary>
        /// <param name="crop">Indicator.Durability().Read sonucu (100x90).</param>
        public static double SwordRedness(Bitmap crop) { return WeaponRedness(crop, false); }

        /// <summary>Sol el silahı: figürün sağ yanında, sağ el kılıcının ayna görüntüsü (figür merkezi x=57 etrafında).
        /// ÇİFT ELLİ silahta sol el kırılınca bu bölge kızarır. Konum aynalama varsayımıdır; gerçek kareyle doğrulanmadı.</summary>
        public static double LeftWeaponRedness(Bitmap crop) { return WeaponRedness(crop, true); }

        /// <summary>Gösterge kırpmasının genişliği: sağ el kılıcı (x 5-43) ile ayna sol el bölgesi (x 71-109) birlikte sığsın.</summary>
        public const int DurabilityWidth = 120;
        const int FigureMirror = 114; // x' = 114 - x

        static double WeaponRedness(Bitmap crop, bool left)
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
                        int cx = left ? FigureMirror - x : x;
                        if (cx < 0 || cx >= crop.Width) continue;
                        Color c = crop.GetPixel(cx, y);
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
