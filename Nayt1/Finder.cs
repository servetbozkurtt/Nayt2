using System.Linq;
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
        /// <summary>0 = otomatik. Profile.UiScale ile setlenir.</summary>
        public static double UiScale;

        public static double[] Scales(Size screen)
        {
            ResolutionContext.Update(screen);
            if (UiScale > 0) return new[] { UiScale };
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
                return Vision.Resample(t, new Rectangle(0, 0, t.Width, t.Height),
                    new Size((int)Math.Round(t.Width * scale), (int)Math.Round(t.Height * scale)));
            }
        }

        /// <summary>Opak pencere başlığı: ortalama piksel farkı küçük olan ilk en iyi yer.</summary>
        public static Match? Window(Bitmap frame, string name, double[] scales, Point? near = null, Rectangle? within = null)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            LastTrace = "";
            var match = WindowCore(frame, name, scales, near, within);
            DevLog.Write("Bulucu", name + " ara kare=" + frame.Width + "x" + frame.Height + " ölçekler=[" + string.Join(";", scales.Select(s => s.ToString("0.###"))) + "]"
                + (near != null ? " yakın=" + near.Value : " bölge=" + (within ?? Rectangle.FromLTRB(frame.Width / 3, 0, frame.Width, frame.Height / 3)))
                + " => " + (match == null ? "BULUNAMADI" : "konum=" + match.Value.At + " ölçek=" + match.Value.Scale.ToString("0.###") + " skor=" + match.Value.Score.ToString("0.###") + " yöntem=" + (LastTrace == "" ? "piksel-farkı" : "korelasyon"))
                + ", " + watch.ElapsedMilliseconds + " ms" + (LastTrace == "" ? "" : " | " + LastTrace));
            return match;
        }

        static Match? WindowCore(Bitmap frame, string name, double[] scales, Point? near, Rectangle? within)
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
                            // Kaba ön eleme: her 3. piksele bak; çok uzaksa tam karşılaştırmaya girme.
                            long coarse = 0, coarseLimit = limit / 6;
                            for (int ty = 0; ty < h && coarse <= coarseLimit; ty += 3)
                            {
                                int ci = (y + ty) * stride + x * 3, cj = ty * ts;
                                for (int k = 0; k < w * 3; k += 9)
                                    coarse += Math.Abs(hay[ci + k] - needle[cj + k]) + Math.Abs(hay[ci + k + 1] - needle[cj + k + 1])
                                        + Math.Abs(hay[ci + k + 2] - needle[cj + k + 2]);
                            }
                            if (coarse > coarseLimit) continue;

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
            // Piksel farkı eşiği gevşek: yanlış ölçekte koyu bir yer de geçebilir. Desen korelasyonuyla doğrula.
            if (best != null)
            {
                var b = best.Value;
                var check = Correlate(frame, name, b.Scale, new Rectangle(b.At.X - 2, b.At.Y - 2, 5, 5), false);
                if (check.Score >= DimMatch) return best;
            }

            // Arayüz şeffaflığı/parlaklığı oyuncuya göre değişir (başlık daha koyu görünebilir): piksel farkı
            // tutmaz ama desen aynıdır. Parlaklık deseninin normalize korelasyonu ile ikinci şans.
            // Hangi ölçeğin gerçekten tuttuğu belli değil: hepsini dene, en iyi korelasyonu seç.
            // Önce bulanıksız (kesin), olmazsa bulanık (ölçeklenmiş yazının alt piksel kaymasına dayanıklı).
            var trace = new System.Text.StringBuilder();
            foreach (bool blur in new[] { false, true })
            {
                Match? top = null;
                foreach (double scale in scales)
                {
                    // Bulanık geçiş yalnızca yeniden örneklenmiş (ölçek != 1) şablon içindir; ölçek 1'de kesin geçiş yeter,
                    // bulanıklık orada yanlış pozitif üretir.
                    if (blur && Math.Abs(scale - 1) < 0.01) continue;
                    var area = near == null
                        ? within ?? Rectangle.FromLTRB(frame.Width / 3, 0, frame.Width, frame.Height / 3)
                        : new Rectangle(near.Value.X - 2, near.Value.Y - 2, 5, 5);
                    var m = Correlate(frame, name, scale, area, blur);
                    trace.Append(blur ? "b" : "k").Append(scale.ToString("0.###")).Append('@').Append(m.At.X).Append(',').Append(m.At.Y).Append('=').Append(m.Score.ToString("0.00")).Append(' ');
                    if (top == null || m.Score > top.Value.Score) top = m;
                }
                if (top != null && top.Value.Score >= DimMatch) { LastTrace = name + " " + trace; return top; }
            }
            LastTrace = name + " " + trace;
            return null;
        }
        /// <summary>Son Window aramasının korelasyon özeti (teşhis için).</summary>
        public static string LastTrace = "";

        const double DimMatch = 0.9;

        /// <summary>Parlaklık deseninin normalize korelasyonu (1 = aynı desen); her konumda, şablonun her 3. pikseliyle.
        /// Yalnızca aranan bölge okunur (bütün kareyi işlemek yavaş).</summary>
        static Match Correlate(Bitmap frame, string name, double scale, Rectangle area, bool blur)
        {
            const int step = 3;
            using (var t = Template(name, scale))
            {
                int w = t.Width, h = t.Height;
                area.Intersect(new Rectangle(0, 0, frame.Width - w + 1, frame.Height - h + 1));
                var best = new Match { Scale = scale, Score = -1 };
                if (area.Width <= 0 || area.Height <= 0) return best;

                var region = new Rectangle(area.Left, area.Top, area.Width + w - 1, area.Height + h - 1);
                int rw = region.Width, rh = region.Height;
                int[] hay, needle = Plane(t, false);
                using (var sub = frame.Clone(region, PixelFormat.Format24bppRgb)) hay = Plane(sub, false);
                if (blur) { hay = Blur(hay, rw, rh); needle = Blur(needle, w, h); }

                var offset = new System.Collections.Generic.List<int>();
                var b = new System.Collections.Generic.List<double>();
                double mean = 0;
                for (int ty = 0; ty < h; ty += step)
                    for (int tx = 0; tx < w; tx += step) { offset.Add(ty * rw + tx); b.Add(needle[ty * w + tx]); mean += needle[ty * w + tx]; }
                mean /= b.Count;
                for (int i = 0; i < b.Count; i++) b[i] -= mean;
                double needleSquares = b.Sum(v => v * v), n = b.Count;
                int[] off = offset.ToArray();
                double[] bb = b.ToArray();

                for (int y = 0; y < area.Height; y++)
                    for (int x = 0; x < area.Width; x++)
                    {
                        int origin = y * rw + x;
                        double sum = 0, squares = 0, cross = 0;
                        for (int i = 0; i < off.Length; i++)
                        {
                            double a = hay[origin + off[i]];
                            sum += a; squares += a * a; cross += a * bb[i];
                        }
                        double variance = squares - sum * sum / n;
                        double score = variance <= 0 || needleSquares <= 0 ? 0 : cross / Math.Sqrt(variance * needleSquares);
                        if (score > best.Score) { best.Score = score; best.At = new Point(area.Left + x, area.Top + y); }
                    }
                return best;
            }
        }
        /// <summary>Teşhis: şablonun, beklenen konumdaki ortalama piksel farkı (küçük = iyi eşleşme).</summary>
        public static double ScoreAt(Bitmap frame, string name, double scale, Point at)
        {
            using (var t = Template(name, scale))
            {
                if (at.X < 0 || at.Y < 0 || at.X + t.Width > frame.Width || at.Y + t.Height > frame.Height) return -1;
                int stride, ts;
                byte[] hay = Bytes(frame, out stride), needle = Bytes(t, out ts);
                long sum = 0;
                for (int y = 0; y < t.Height; y++)
                    for (int k = 0; k < t.Width * 3; k++)
                        sum += Math.Abs(hay[(at.Y + y) * stride + at.X * 3 + k] - needle[y * ts + k]);
                return (double)sum / (t.Width * t.Height * 3);
            }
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

        /// <summary>3x3 ortalama bulanıklaştırma: ölçeklenmiş yazının yarım piksellik kaymasına dayanıklılık.</summary>
        static int[] Blur(int[] src, int w, int h)
        {
            var dst = new int[src.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int sum = 0, n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int yy = y + dy, xx = x + dx;
                            if (yy < 0 || xx < 0 || yy >= h || xx >= w) continue;
                            sum += src[yy * w + xx]; n++;
                        }
                    dst[y * w + x] = sum / n;
                }
            return dst;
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
            stride = b.Width * 3;
            return Vision.Pixels(b);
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
