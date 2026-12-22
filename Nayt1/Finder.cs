using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Nayt1
{
    public struct Match
    {
        public Point At;       // karede bulunan sol üst köşe
        public double Scale;   // arayüzün 1920x1080 kaydına göre ölçeği
        public double Score;
    }

    /// <summary>
    /// Arayüz parçalarını karede arar. Arayüz ya aynı piksel boyutunda kalır ya da ekranla birlikte
    /// ölçeklenir; bu yüzden 1 ve ekran oranları denenir.
    /// </summary>
    public static class Finder
    {
        public static double[] Scales(Size screen)
        {
            ResolutionContext.Update(screen);
            var scales = new List<double> { 1 };
            foreach (double s in new[] { screen.Width / 1920.0, screen.Height / 1080.0 })
                if (scales.TrueForAll(x => Math.Abs(x - s) > 0.01)) scales.Add(s);
            return scales.ToArray();
        }

        public static Bitmap Template(string name, double scale)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Nayt1.Templates." + name + ".png"))
            using (var t = new Bitmap(stream))
            {
                var result = new Bitmap((int)Math.Round(t.Width * scale), (int)Math.Round(t.Height * scale), PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(result))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    g.DrawImage(t, new Rectangle(Point.Empty, result.Size));
                }
                return result;
            }
        }

        /// <summary>Opak pencere başlığı: ortalama piksel farkı küçük olan ilk en iyi yer.</summary>
        public static Match? Window(Bitmap frame, string name, double[] scales, Point? near = null, Rectangle? within = null)
        {
            int stride;
            byte[] hay = Bytes(frame, out stride);
            Match? best = null;
            foreach (double scale in scales)
                using (var t = Template(name, scale))
                {
                    int ts;
                    byte[] needle = Bytes(t, out ts);
                    int w = t.Width, h = t.Height;
                    long limit = (long)((scale == 1 ? 20 : 32) * w * h * 3);
                    // Varsayılan sağ üst (pencere başlıkları); within başka bölge, near yalnızca bilinen yerin çevresi.
                    var area = near == null
                        ? within ?? Rectangle.FromLTRB(frame.Width / 3, 0, frame.Width, frame.Height / 3)
                        : new Rectangle(near.Value.X - 2, near.Value.Y - 2, 5, 5);
                    area.Intersect(new Rectangle(0, 0, frame.Width - w + 1, frame.Height - h + 1));
                    for (int y = area.Top; y < area.Bottom; y++)
                        for (int x = area.Left; x < area.Right; x++)
                        {
                            long sum = 0;
                            for (int ty = 0; ty < h && sum <= limit; ty++)
                            {
                                int i = (y + ty) * stride + x * 3, j = ty * ts;
                                for (int k = 0; k < w * 3 && sum <= limit; k += 3)
                                    sum += Math.Abs(hay[i + k] - needle[j + k]) + Math.Abs(hay[i + k + 1] - needle[j + k + 1])
                                        + Math.Abs(hay[i + k + 2] - needle[j + k + 2]);
                            }
                            if (sum > limit) continue;
                            double score = (double)sum / (w * h * 3);
                            if (best == null || score < best.Value.Score)
                            {
                                best = new Match { At = new Point(x, y), Scale = scale, Score = score };
                                limit = sum;
                            }
                        }
                }
            return best;
        }

        /// <summary>
        /// Yarı saydam simge: arka plan ve saydamlık değişse de desen korunur, bu yüzden normalize
        /// korelasyon (1 = aynı desen) kullanılır. redness: parlaklık yerine kırmızılık (R-G) deseni.
        /// </summary>
        public static Match Shape(Bitmap frame, string name, double scale, Rectangle area, bool redness)
        {
            using (var t = Template(name, scale))
            {
                int w = t.Width, h = t.Height, fw = frame.Width;
                int[] hay = Plane(frame, redness), needle = Plane(t, redness);
                // ortalama yalnızca karşılaştırmada kullanılan (2 adımlı) piksellerden alınır
                double mean = 0;
                int count = 0;
                for (int ty = 0; ty < h; ty += 2)
                    for (int tx = 0; tx < w; tx += 2) { mean += needle[ty * w + tx]; count++; }
                mean /= count;

                area.Intersect(new Rectangle(0, 0, frame.Width - w + 1, frame.Height - h + 1));
                var best = new Match { Scale = scale, Score = -1 };
                Action<int, int> test = (x, y) =>
                {
                    double sum = 0, squares = 0, cross = 0, needleSquares = 0;
                    int n = 0;
                    for (int ty = 0; ty < h; ty += 2)
                        for (int tx = 0; tx < w; tx += 2)
                        {
                            double a = hay[(y + ty) * fw + x + tx], b = needle[ty * w + tx] - mean;
                            sum += a; squares += a * a; cross += a * b; needleSquares += b * b;
                            n++;
                        }
                    double variance = squares - sum * sum / n;
                    double score = variance <= 0 || needleSquares <= 0 ? 0 : cross / Math.Sqrt(variance * needleSquares);
                    if (score > best.Score) { best.Score = score; best.At = new Point(x, y); }
                };

                for (int y = area.Top; y < area.Bottom; y += 2)
                    for (int x = area.Left; x < area.Right; x += 2) test(x, y);
                Point coarse = best.At;
                for (int y = Math.Max(area.Top, coarse.Y - 1); y <= Math.Min(area.Bottom - 1, coarse.Y + 1); y++)
                    for (int x = Math.Max(area.Left, coarse.X - 1); x <= Math.Min(area.Right - 1, coarse.X + 1); x++) test(x, y);
                return best;
            }
        }

        static int[] Plane(Bitmap b, bool redness)
        {
            int stride;
            byte[] p = Bytes(b, out stride);
            var result = new int[b.Width * b.Height];
            for (int y = 0; y < b.Height; y++)
                for (int x = 0; x < b.Width; x++)
                {
                    int i = y * stride + x * 3; // BGR
                    result[y * b.Width + x] = redness ? p[i + 2] - p[i + 1] : (p[i] + p[i + 1] + p[i + 2]) / 3;
                }
            return result;
        }

        static byte[] Bytes(Bitmap b, out int stride)
        {
            var data = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            stride = data.Stride;
            var result = new byte[data.Stride * b.Height];
            Marshal.Copy(data.Scan0, result, 0, result.Length);
            b.UnlockBits(data);
            return result;
        }
    }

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
        public static Indicator Durability() { return new Indicator("figure", new Size(100, 90), new Point(40, 6), false, 0.65); }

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
            var result = new Bitmap(crop.Width, crop.Height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(result))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(frame, new Rectangle(Point.Empty, crop), source, GraphicsUnit.Pixel);
            }
            return result;
        }
    }
}
