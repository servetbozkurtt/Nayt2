using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Nayt1
{
    /// <summary>Sol üstteki "Lv54" ve alttaki "EXP:50.74%" yazılarını okur. Emin değilse null döner.</summary>
    public static class Hud
    {
        const int GlyphWidth = 6, GlyphHeight = 9;

        /// <summary>
        /// Sol üstteki "Lv54". Oyun bunu Verdana 11 px ile (yumuşatmasız) çizdiği için her seviye aynı
        /// yazıyla çizilip karşılaştırılır. Net bir eşleşme yoksa null.
        /// </summary>
        public static int? Level(Bitmap frame)
        {
            const int width = 40, height = 8, digitsStart = 12; // "Lv" 12 sütun; oyundaki 'v' 1 px farklı, karşılaştırılmaz
            int best = 0, bestMiss = int.MaxValue, secondMiss = int.MaxValue;
            var area = new bool[90, 40];
            for (int y = 0; y < 40 && y < frame.Height; y++)
                for (int x = 0; x < 90 && x < frame.Width; x++) area[x, y] = IsInk(frame.GetPixel(x, y));

            for (int level = 1; level <= 83; level++)
            {
                bool[,] mask = Render("Lv" + level, width, height);
                int end = width - 1;
                while (end > digitsStart && !Any(mask, end, height)) end--;
                end += 6; // rakamdan sonra addan önceki boşluk da karşılaştırılır: "Lv5", "Lv54"ün başıyla eşleşmesin
                int miss = int.MaxValue;
                for (int top = 10; top <= 22; top++)
                    for (int left = 24; left <= 40; left++)
                    {
                        int count = 0;
                        for (int y = 0; y < height && count < miss; y++)
                            for (int x = 0; x < end && x < width; x += x == 4 ? digitsStart - 4 : 1) // 'L' hizayı tutar
                                if (area[left + x, top + y] != mask[x, y]) count++;
                        miss = Math.Min(miss, count);
                    }
                if (miss < bestMiss) { secondMiss = bestMiss; bestMiss = miss; best = level; }
                else secondMiss = Math.Min(secondMiss, miss);
            }
            return bestMiss <= 6 && secondMiss - bestMiss >= 3 ? best : (int?)null; // videoda: doğru 4, sonraki 11
        }

        static bool Any(bool[,] mask, int column, int height)
        {
            for (int y = 0; y < height; y++)
                if (mask[column, y]) return true;
            return false;
        }

        /// <summary>Yazıyı ilk mürekkepli satır ve sütundan başlayan bir maskeye çizer.</summary>
        static bool[,] Render(string text, int width, int height)
        {
            using (var bmp = new Bitmap(width + 10, height + 12))
            using (var g = Graphics.FromImage(bmp))
            using (var font = new Font("Verdana", 11, GraphicsUnit.Pixel))
            {
                g.Clear(Color.Black);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
                g.DrawString(text, font, Brushes.White, 0, 0, StringFormat.GenericTypographic);
                int left = bmp.Width, top = bmp.Height;
                for (int y = 0; y < bmp.Height; y++)
                    for (int x = 0; x < bmp.Width; x++)
                        if (IsInk(bmp.GetPixel(x, y))) { left = Math.Min(left, x); top = Math.Min(top, y); }
                var mask = new bool[width, height];
                for (int y = 0; y < height && top + y < bmp.Height; y++)
                    for (int x = 0; x < width && left + x < bmp.Width; x++) mask[x, y] = IsInk(bmp.GetPixel(left + x, top + y));
                return mask;
            }
        }

        public static double? Exp(Bitmap frame)
        {
            var bottom = new Rectangle(
                0,
                frame.Height - (int)(60 * ResolutionContext.ScaleY),
                frame.Width / 2,
                (int)(60 * ResolutionContext.ScaleY));
            string text = ReadAfter(frame, "exp", bottom);
            double exp;
            // Biçim her zaman iki ondalıklı; eksik okunan rakam sayıyı değiştirmesin.
            if (text == null || text.Length < 4 || text.IndexOf('.') != text.Length - 3) return null;
            return double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out exp) && exp >= 0 && exp < 100
                ? exp : (double?)null;
        }

        static string ReadAfter(Bitmap frame, string label, Rectangle area)
        {
            var match = Finder.Window(frame, label, Finder.Scales(frame.Size), null, area);
            if (match == null) return null;
            using (var t = Finder.Template(label, match.Value.Scale))
            using (var digits = Finder.Template("digits", 1))
            {
                var band = new Rectangle(match.Value.At.X + t.Width, match.Value.At.Y, (int)(70 * match.Value.Scale), t.Height);
                band.Intersect(new Rectangle(Point.Empty, frame.Size));
                string text = "";
                int previousEnd = -1;
                foreach (var glyph in Glyphs(frame, band))
                {
                    if (previousEnd >= 0 && glyph.X - previousEnd > 3) break;
                    previousEnd = glyph.Right;
                    if (glyph.Height <= 3 && glyph.Width <= 3) { text += "."; continue; }
                    int digit = Recognize(frame, glyph, digits);
                    if (digit < 0) break;
                    text += digit;
                }
                return text;
            }
        }

        /// <summary>
        /// Adı verilen canavar seçili mi: adı ekranda (Verdana 13 px) görünmeli ve üstünde yeşil hedef
        /// üçgeni olmalı. Seçili olmayan canavarların adı da görünebildiği için üçgen şart.
        /// </summary>
        public static bool IsTargeted(Bitmap frame, string name)
        {
            var data = frame.LockBits(new Rectangle(Point.Empty, frame.Size), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            var pixels = new byte[data.Stride * frame.Height];
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            int stride = data.Stride, width = frame.Width, height = frame.Height;
            frame.UnlockBits(data);

            var white = new bool[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y * stride + x * 3;
                    white[y * width + x] = pixels[i] + pixels[i + 1] + pixels[i + 2] > 540;
                }

            foreach (double scale in Finder.Scales(frame.Size))
            {
                bool[,] mask = Render(name, (int)Math.Round(13 * scale));
                int w = mask.GetLength(0), h = mask.GetLength(1);
                var ink = new List<int>();
                var blank = new List<int>();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++) (mask[x, y] ? ink : blank).Add(y * width + x);
                Shuffle(ink); // ilk pikseller yazının her yerinden gelsin, yanlış konum hemen elensin
                int allowedMiss = ink.Count / 5, allowedNoise = blank.Count / 8;

                for (int top = 40; top < height * 3 / 4 - h; top++)
                    for (int left = 0; left < width - w; left++)
                    {
                        int origin = top * width + left, miss = 0, noise = 0;
                        for (int k = 0; k < ink.Count && miss <= allowedMiss; k++)
                            if (!white[origin + ink[k]]) miss++;
                        if (miss > allowedMiss) continue;
                        for (int k = 0; k < blank.Count && noise <= allowedNoise; k++)
                            if (white[origin + blank[k]]) noise++;
                        if (noise <= allowedNoise && HasMarker(pixels, stride, frame.Size, left + w / 2, top, scale)) return true;
                    }
            }
            return false;
        }

        static void Shuffle(List<int> list)
        {
            var random = new Random(1);
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1), t = list[i];
                list[i] = list[j];
                list[j] = t;
            }
        }

        static bool HasMarker(byte[] pixels, int stride, Size size, int center, int nameTop, double scale)
        {
            int half = (int)(40 * scale), count = 0;
            for (int y = Math.Max(0, nameTop - (int)(110 * scale)); y < nameTop - 5; y++)
                for (int x = Math.Max(0, center - half); x < Math.Min(size.Width, center + half); x++)
                {
                    int i = y * stride + x * 3; // BGR
                    int b = pixels[i], g = pixels[i + 1], r = pixels[i + 2];
                    if (g > 160 && g * 10 > r * 12 && g * 10 > b * 13) count++;
                }
            return count > 300 * scale * scale;
        }

        /// <summary>Verdana yazısının sıkı maskesi.</summary>
        static bool[,] Render(string text, int size)
        {
            using (var bmp = new Bitmap(size * (text.Length + 2), size * 2))
            using (var g = Graphics.FromImage(bmp))
            using (var font = new Font("Verdana", size, GraphicsUnit.Pixel))
            {
                g.Clear(Color.Black);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
                g.DrawString(text, font, Brushes.White, 0, 0, StringFormat.GenericTypographic);
                int left = bmp.Width, top = bmp.Height, right = 0, bottom = 0;
                for (int y = 0; y < bmp.Height; y++)
                    for (int x = 0; x < bmp.Width; x++)
                        if (IsInk(bmp.GetPixel(x, y)))
                        {
                            left = Math.Min(left, x); top = Math.Min(top, y);
                            right = Math.Max(right, x); bottom = Math.Max(bottom, y);
                        }
                var mask = new bool[right - left + 1, bottom - top + 1];
                for (int y = top; y <= bottom; y++)
                    for (int x = left; x <= right; x++) mask[x - left, y - top] = IsInk(bmp.GetPixel(x, y));
                return mask;
            }
        }

        static bool IsInk(Color c) { return c.R + c.G + c.B > 390; }

        /// <summary>Banttaki yazı karakterlerinin sıkı sınır kutuları, soldan sağa.</summary>
        public static List<Rectangle> Glyphs(Bitmap frame, Rectangle band)
        {
            var result = new List<Rectangle>();
            int start = -1, top = int.MaxValue, bottom = -1;
            for (int x = band.Left; x <= band.Right; x++)
            {
                bool any = false;
                if (x < band.Right)
                    for (int y = band.Top; y < band.Bottom; y++)
                        if (IsInk(frame.GetPixel(x, y))) { any = true; top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
                if (any && start < 0) start = x;
                if (!any && start >= 0)
                {
                    result.Add(Rectangle.FromLTRB(start, top, x, bottom + 1));
                    start = -1;
                    top = int.MaxValue;
                    bottom = -1;
                }
            }
            return result;
        }

        /// <summary>Karakteri sabit ızgaraya örnekler; son eleman en/boy oranıdır ('1' ile diğerleri ayrılsın).</summary>
        public static double[] Shape(Bitmap frame, Rectangle glyph)
        {
            var result = new double[GlyphWidth * GlyphHeight + 1];
            for (int gy = 0; gy < GlyphHeight; gy++)
                for (int gx = 0; gx < GlyphWidth; gx++)
                {
                    int ink = 0;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                        {
                            int x = glyph.X + (int)((gx + (sx + 0.5) / 4) * glyph.Width / GlyphWidth);
                            int y = glyph.Y + (int)((gy + (sy + 0.5) / 4) * glyph.Height / GlyphHeight);
                            if (IsInk(frame.GetPixel(x, y))) ink++;
                        }
                    result[gy * GlyphWidth + gx] = ink / 16.0;
                }
            result[GlyphWidth * GlyphHeight] = (double)glyph.Width / glyph.Height;
            return result;
        }

        /// <param name="digits">0-9 sırasıyla, her biri 6x9; ikinci satır en/boy oranı (x100 gri ton).</param>
        static int Recognize(Bitmap frame, Rectangle glyph, Bitmap digits, IGlyphRecognizer recognizer = null)
        {
            // Hybrid: recognizer provided and capable → try ML first
            if (recognizer != null)
            {
                int? mlResult = recognizer.Recognize(glyph);
                if (mlResult >= 0) return mlResult;
                // ML uncertain or failed → fall through to traditional
            }

            // Traditional fallback
            double[] shape = Shape(frame, glyph);
            int best = -1;
            double bestScore = 0.22;
            for (int d = 0; d < 10; d++)
            {
                double sum = 0;
                for (int y = 0; y < GlyphHeight; y++)
                    for (int x = 0; x < GlyphWidth; x++)
                        sum += Math.Abs(shape[y * GlyphWidth + x] - digits.GetPixel(d * GlyphWidth + x, y).R / 255.0);
                double aspect = digits.GetPixel(d * GlyphWidth, GlyphHeight).R / 100.0;
                double score = sum / (GlyphWidth * GlyphHeight) + Math.Abs(shape[GlyphWidth * GlyphHeight] - aspect) * 0.3;
                if (score < bestScore) { bestScore = score; best = d; }
            }
            return best;
        }

        // Static hybrid recognizer - ML öncelikli, başarısızsa geleneksel
        private static IGlyphRecognizer _recognizer = CreateRecognizer();

        private static IGlyphRecognizer CreateRecognizer()
        {
            // Try loading ML model first
            try
            {
                string modelPath = System.IO.Path.Combine(
                    System.IO.Path.GetDirectoryName(
                        System.Reflection.Assembly.GetExecutingAssembly().Location),
                    "digit_recognizer.onnx");
                if (System.IO.File.Exists(modelPath))
                {
                    return new MlGlyphRecognizer(modelPath);
                }
            }
            catch { /* Model not found, use traditional */ }

            // Fallback to traditional recognizer using embedded digits bitmap
            return new TraditionalGlyphRecognizer();
        }

        // Geleneksel tanıyıcı - digits bitmap'i ile Shape karşılaştırması
        private class TraditionalGlyphRecognizer : IGlyphRecognizer
        {
            private readonly Bitmap _digits;

            public TraditionalGlyphRecognizer()
            {
                // Embedded digits.png resource'undan bitmap oluştur
                using (var stream = System.Reflection.Assembly.GetExecutingAssembly().
                    GetManifestResourceStream("Nayt1.Templates.digits.png"))
                using (var bmp = new Bitmap(stream))
                {
                    _digits = new Bitmap(bmp);
                }
            }

            public int? Recognize(Bitmap glyphBitmap)
            {
                // Existing logic: Shape() + digit comparison
                double[] shape = Shape(glyphBitmap, new Rectangle(0, 0, GlyphWidth, GlyphHeight));
                int best = -1;
                double bestScore = 0.22;
                for (int d = 0; d < 10; d++)
                {
                    double sum = 0;
                    for (int y = 0; y < GlyphHeight; y++)
                        for (int x = 0; x < GlyphWidth; x++)
                            sum += Math.Abs(shape[y * GlyphWidth + x] - _digits.GetPixel(d * GlyphWidth + x, y).R / 255.0);
                    double aspect = _digits.GetPixel(d * GlyphWidth, GlyphHeight).R / 100.0;
                    double score = sum / (GlyphWidth * GlyphHeight) + Math.Abs(shape[GlyphWidth * GlyphHeight] - aspect) * 0.3;
                    if (score < bestScore) { bestScore = score; best = d; }
                }
                return best;
            }
        }
    }

    /// <summary>
    /// Glyph tanıyıcı arayüzü - geleneksel ve ML implementasyonları arasında paylaşım.
    /// </summary>
    public interface IGlyphRecognizer
    {
        /// <summary>
        /// Glyph bitmap'inden rakamı tanır. Güvandsızsa null döndürür.
        /// </summary>
        /// <param name="glyphBitmap">Tanınacak glyph bitmap'i</param>
        /// <returns>Tahmin edilen rakam (0-9) veya null (güven yetersiz)</returns>
        int? Recognize(Bitmap glyphBitmap);
    }
}
