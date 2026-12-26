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
        /// Sol üstteki "Lv54". Önce "L" harfi (dik çizgi + taban) çapa olarak aranır, sonraki iki hücre rakam şablonlarıyla
        /// karşılaştırılır (<see cref="Digits"/>). Emin değilse null: yanlış seviye okumak okumamaktan kötüdür.
        /// </summary>
        public static int? Level(Bitmap frame)
        {
            var reference = new Rectangle(0, 0, 90, 40);
            double sc = UiSpace.Scale();
            // Arayüz çoğu çözünürlükte aynı piksel boyutunda kalır; tutmazsa ölçeklenmiş arayüz için 1080p boyutuna indirilip denenir.
            int? level = MatchLevel(Digits.Ink(frame, Rectangle.Intersect(reference, new Rectangle(Point.Empty, frame.Size)), false));
            if (level == null && Math.Abs(sc - 1) >= 0.01)
                using (var crop = Vision.Resample(frame, UiSpace.TopLeft(frame.Size, reference), reference.Size))
                    level = MatchLevel(Digits.Ink(crop, reference, false));
            if (level == null) DumpLevelArea(frame, null, "okunamadı: " + LastLevelTrace);
            return level;
        }

        static int? MatchLevel(float[,] ink)
        {
            const int digitsAt = 12, height = 8; // "L" dik çizgisinin 12 px sağında ilk rakam hücresi
            double best = double.MaxValue; int level = 0; double worst = 0, margin = 0;
            for (int top = 8; top <= 26; top++)
                for (int left = 24; left <= 46; left++)
                {
                    // 'L': 8 satır dolu dik çizgi, hemen sağı üstte boş, tabanı dolu.
                    double stem = Digits.Amount(ink, left, top, 1, height), right = Digits.Amount(ink, left + 1, top, 3, height - 1);
                    double foot = Digits.Amount(ink, left + 1, top + height - 1, 3, 1);
                    if (stem < 4.5 || right > 5 || foot < 2) continue;
                    double c1, m1, c2, m2;
                    int d1 = Digits.Best(ink, left + digitsAt, top, true, out c1, out m1);
                    if (d1 == 0) continue;
                    int d2 = Digits.Best(ink, left + digitsAt + Digits.Pitch, top, true, out c2, out m2);
                    bool single = Digits.Amount(ink, left + digitsAt + Digits.Pitch, top, 4, height) < 3; // tek haneli: rakamdan sonra boşluk
                    double cost = single ? c1 : (c1 + c2) / 2;
                    if (cost >= best) continue;
                    best = cost;
                    level = single ? d1 : d1 * 10 + d2;
                    worst = single ? c1 : Math.Max(c1, c2);
                    margin = single ? m1 : Math.Min(m1, m2);
                }
            LastLevelTrace = level == 0 ? "'Lv' yazısı bulunamadı" : "Lv" + level + " en kötü rakam farkı=" + worst.ToString("0.0") + " en küçük güven=" + margin.ToString("0.0");
            return level > 0 && level <= 83 && worst <= DigitMaxCost && margin >= DigitMinMargin ? level : (int?)null;
        }

        // Kayıpsız karede doğru rakamın farkı ~0-2, en yakın yanlış rakamınki 8+.
        const double DigitMaxCost = 9, DigitMinMargin = 2.5;

        /// <summary>Son Level() okumasının ayrıntısı (log için).</summary>
        public static string LastLevelTrace = "";

        static bool levelDumped;

        /// <summary>Seviye okunamadığında sol üst bölgeyi büyütüp exe'nin yanına kaydeder: geliştirici başka bilgisayardaki sorunu karede görebilsin.</summary>
        static void DumpLevelArea(Bitmap frame, object area, string why)
        {
            if (levelDumped) return;
            levelDumped = true;
            try
            {
                int w = Math.Min(frame.Width, 160), h = Math.Min(frame.Height, 60);
                using (var crop = frame.Clone(new Rectangle(0, 0, w, h), System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                using (var big = new Bitmap(w * 5, h * 5))
                {
                    using (var g = Graphics.FromImage(big))
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                        g.DrawImage(crop, new Rectangle(0, 0, w * 5, h * 5), 0, 0, w, h, GraphicsUnit.Pixel);
                    }
                    string path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "debug_level.png");
                    big.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                    DevLog.Write("Seviye", "Sol üst bölge kaydedildi (" + why + "): " + path + " kare=" + frame.Size + " arayüz ölçeği=" + UiSpace.Scale());
                }
            }
            catch (Exception ex) { DevLog.Write("Seviye", "Sol üst bölge kaydedilemedi: " + ex.Message); }
        }


        /// <summary>Son Position() okumasının nedeni (teşhis logu için).</summary>
        public static string LastPositionTrace = "";

        // Konum yazısı bölgesi (sol üst, 1080p kaydı). Rakamlar 7 px aralıklı hücrelerde; 2-8. satırlar rakam satırları.
        static readonly Rectangle PositionBand = new Rectangle(52, 77, 126, 11);
        const int DigitPitch = Digits.Pitch, DigitTop = 2;

        /// <summary>
        /// Sol üstteki "Karus 1045, 986" konum yazısı (HP/MP çubuklarının altı). Rakamlar tek tek kesilmez: bazı PC'lerde yazı
        /// yumuşatması yüzünden komşu rakamlar birbirine değiyor. Bunun yerine yazının tamamı "n rakam, virgül, n rakam" dizilimi
        /// olarak sabit aralıklı şablonlarla eşleştirilir; mürekkebin hepsini en iyi açıklayan dizilim kazanır.
        /// Emin değilse null; neden <see cref="LastPositionTrace"/> içinde.
        /// </summary>
        public static Point? Position(Bitmap frame)
        {
            var area = UiSpace.TopLeft(frame.Size, PositionBand); // sol üste tutunur
            if (area.Width < 60 || area.Height < 8) { LastPositionTrace = "bölge kare dışında " + area; return null; }
            int w = PositionBand.Width;
            float[,] ink;
            using (var crop = Vision.Resample(frame, area, PositionBand.Size))
                ink = Digits.Ink(crop, new Rectangle(0, DigitTop, w, 7), true);

            // Sütun mürekkebi ve sağdan toplamı; hücre başına en iyi rakam ve maliyeti (hücredeki açıklanmayan fark).
            var column = new double[w]; var suffix = new double[w + 1];
            for (int x = w - 1; x >= 0; x--) { for (int y = 0; y < 7; y++) column[x] += ink[x, y]; suffix[x] = suffix[x + 1] + column[x]; }
            if (suffix[0] < 20) { LastPositionTrace = "konum yazısı yok (mürekkep=" + suffix[0].ToString("0") + ")"; return null; }
            var digit = new int[w]; var gain = new double[w]; var second = new double[w]; var cell = new double[w];
            for (int x = 0; x + DigitPitch <= w; x++)
            {
                double own = 0, cost, margin1;
                for (int c = 0; c < DigitPitch; c++) own += column[x + c];
                digit[x] = Digits.Best(ink, x, 0, false, out cost, out margin1);
                gain[x] = cost - own;       // bu hücreyi rakam saymanın toplam maliyete etkisi
                second[x] = margin1;        // ikinci adaya fark (güven)
                cell[x] = cost;
            }

            double top = double.MaxValue, bestTotal = 0; int bestStart = -1, bestLeft = 0, bestGap = 0, bestRight = 0;
            for (int start = 20; start + 2 * DigitPitch < w; start++)
            {
                // Sayının solunda etiketle ("Karus") arasında boşluk olmalı; rakam arası boşluk en çok 3 px.
                double before = 0;
                for (int c = 1; c <= 5; c++) before += column[start - c];
                if (before > 1.5) continue;
                double leftGain = 0;
                for (int n1 = 1; n1 <= 4 && start + n1 * DigitPitch <= w - DigitPitch; n1++)
                {
                    leftGain += gain[start + (n1 - 1) * DigitPitch];
                    for (int gap = 5; gap <= 7; gap++) // virgül + boşluk
                    {
                        int right = start + n1 * DigitPitch + gap;
                        double rightGain = 0;
                        for (int n2 = 1; n2 <= 4 && right + n2 * DigitPitch <= w; n2++)
                        {
                            rightGain += gain[right + (n2 - 1) * DigitPitch];
                            double total = suffix[start] + leftGain + rightGain;
                            // Yalnız açıklanmayana bakılırsa sağdaki boş alan kazanır: açıklanan mürekkep ödüllendirilir.
                            double score = 2 * total - suffix[start];
                            if (score < top) { top = score; bestTotal = total; bestStart = start; bestLeft = n1; bestGap = gap; bestRight = n2; }
                        }
                    }
                }
            }
            if (bestStart < 0) { LastPositionTrace = "sayı başlangıcı bulunamadı"; return null; }
            string text = ""; double margin = double.MaxValue, worst = 0;
            for (int i = 0; i < bestLeft + bestRight; i++)
            {
                int at = bestStart + i * DigitPitch + (i >= bestLeft ? bestGap : 0);
                if (i == bestLeft) text += ",";
                text += digit[at];
                margin = Math.Min(margin, second[at]);
                worst = Math.Max(worst, cell[at]);
            }
            LastPositionTrace = text + " (en kötü rakam farkı=" + worst.ToString("0.0") + ", en küçük güven=" + margin.ToString("0.0") + ", başlangıç=" + bestStart + ", ara=" + bestGap + ")";
            if (worst > DigitMaxCost || margin < DigitMinMargin) { LastPositionTrace = "emin değil: " + LastPositionTrace; return null; }
            var parts = text.Split(',');
            return new Point(int.Parse(parts[0]), int.Parse(parts[1]));
        }

        public static double? Exp(Bitmap frame)
        {
            // EXP yazısı sol alta tutunur: alttan 60 px (arayüz ölçeğiyle), yatayda sol yarı.
            var bottom = UiSpace.BottomLeft(frame.Size, new Rectangle(0, 1020, 960, 60));
            bottom.Width = Math.Max(bottom.Width, frame.Width / 2);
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
        /// <summary>Son başarılı IsTargeted'te yeşil hedef üçgeninin merkezi (canavarın ekrandaki yeri için).</summary>
        /// <summary>
        /// Karakterin kendi HP ve MP doluluğu (0-1); sol üstteki kırmızı/mavi çubuklar. Çubuklar boşaldıkça sağdan koyulaşır:
        /// dolu sütunlar sayılır, en sağdaki dolu sütun oranı verir. Yazı (sayılar) satırlarına bakılmaz, yalnızca çubuğun
        /// üst ve alt kenar satırları okunur. Çubuk okunamazsa (ör. arayüz kapalı) ilgili değer null.
        /// </summary>
        public static void Vitals(Bitmap frame, out double? hp, out double? mp)
        {
            hp = Bar(frame, new Rectangle(28, 36, 189, 12), true);
            mp = Bar(frame, new Rectangle(28, 52, 189, 12), false);
        }

        static double? Bar(Bitmap frame, Rectangle reference, bool red)
        {
            var area = UiSpace.TopLeft(frame.Size, reference);
            if (area.Width < 20 || area.Height < 8) return null;
            var px = Vision.Pixels(frame, area);
            int[] rows = { 1, area.Height - 2 }; // sayı yazısı ortada; kenar satırları temiz
            int last = -1, filledColumns = 0;
            for (int x = 0; x < area.Width; x++)
            {
                bool filled = false;
                foreach (int y in rows)
                {
                    int i = (y * area.Width + x) * 3;
                    int b = px[i], g = px[i + 1], r = px[i + 2];
                    if (red ? (r > 110 && g < 80 && b < 80) : (b > 120 && b > r + 60)) filled = true;
                }
                if (filled) { last = x; filledColumns++; }
            }
            // Çubuk hiç görünmüyorsa (dolu sütun yok): ya HP 0 ya okunamıyor; ikisini ayıramayız, güvenli taraf: null.
            if (filledColumns < 3) return null;
            return Math.Min(1.0, (last + 1.0) / area.Width);
        }

        public static Point LastMarker;
        /// <summary>Son başarılı IsTargeted'te canavar adının üst orta noktası.</summary>
        public static Point LastNameTop;

        /// <summary>
        /// Ekranın üst ortasındaki hedef can çubuğunun doluluğu (0-1). Hedef seçili değilse null.
        /// Kırmızı çubuk ~210 px (1080p), en çok kırmızı içeren satırın uzunluğu doluluğu verir.
        /// </summary>
        public static double? TargetHealth(Bitmap frame)
        {
            double s = UiSpace.Scale();
            var area = UiSpace.TopCenter(frame.Size, new Rectangle(830, 28, 240, 36)); // üst ortaya tutunur
            if (area.Width < 10) return null;
            var px = Vision.Pixels(frame, area);
            int best = 0;
            for (int y = 0; y < area.Height; y++)
            {
                int count = 0;
                for (int x = 0; x < area.Width; x++)
                {
                    int i = (y * area.Width + x) * 3;
                    int b = px[i], g = px[i + 1], r = px[i + 2];
                    if (r > 140 && g < 70 && b < 70) count++;
                }
                best = Math.Max(best, count);
            }
            if (best < 12 * s) return null;
            return Math.Min(1.0, best / (205.0 * s));
        }

        /// <summary>
        /// Verilen canavar seçili mi: seçili hedefin adı ekranın üst ortasında, can çubuğunun üstünde yazar. Ad, oyunun kendi harf
        /// pikselleriyle (target_*.png: beyaz = harf, siyah = kontur, gri = arkaplan) eşlenir. Yazının rengi canavarın seviyesine
        /// göre değişir, bu yüzden yalnızca parlaklığa bakılır; arkaplan hiç sayılmaz (arkada koyu bir yapı olabilir).
        /// </summary>
        public static bool IsTargeted(Bitmap frame, string name)
        {
            LastTargetScore = 0;
            double scale = UiSpace.Scale();
            var strip = UiSpace.TopCenter(frame.Size, new Rectangle(780, 4, 360, 34));
            if (strip.Width < 20 || strip.Height < 10) return false;
            var pixels = Vision.Pixels(frame, strip);
            using (var template = Finder.Template(name == "Burning Skeleton" ? "target_burning" : "target_champion", scale))
            {
                int w = template.Width, h = template.Height;
                var mask = Vision.Pixels(template);
                var ink = new List<Point>(); var outline = new List<Point>();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int v = mask[(y * w + x) * 3];
                        if (v > 200) ink.Add(new Point(x, y)); else if (v < 50) outline.Add(new Point(x, y));
                    }
                for (int top = 0; top + h <= strip.Height; top++)
                    for (int left = 0; left + w <= strip.Width; left++)
                    {
                        int offset = (top * strip.Width + left) * 3, dark = 0, bright = 0;
                        foreach (var p in outline)
                        {
                            int i = offset + (p.Y * strip.Width + p.X) * 3;
                            if (pixels[i] + pixels[i + 1] + pixels[i + 2] < 130) dark++;
                        }
                        if (dark < outline.Count * TargetMatch) continue;
                        foreach (var p in ink)
                        {
                            int i = offset + (p.Y * strip.Width + p.X) * 3;
                            if (Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2])) > 140) bright++;
                        }
                        LastTargetScore = Math.Max(LastTargetScore, Math.Min(dark / (double)outline.Count, bright / (double)ink.Count));
                    }
            }
            return LastTargetScore >= TargetMatch;
        }

        const double TargetMatch = 0.88;
        /// <summary>Son IsTargeted çağrısında adın eşleşme oranı (0-1; 0 = kontur hiçbir yerde tutmadı).</summary>
        public static double LastTargetScore;

        static bool IsTargetedAboveMonster(Bitmap frame, string name)
        {
            var pixels = Vision.Pixels(frame);
            int stride = frame.Width * 3, width = frame.Width, height = frame.Height;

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
                        if (noise <= allowedNoise && HasMarker(pixels, stride, frame.Size, left + w / 2, top, scale)) { LastNameTop = new Point(left + w / 2, top); return true; }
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
            long sumX = 0, sumY = 0;
            for (int y = Math.Max(0, nameTop - (int)(110 * scale)); y < nameTop - 5; y++)
                for (int x = Math.Max(0, center - half); x < Math.Min(size.Width, center + half); x++)
                {
                    int i = y * stride + x * 3; // BGR
                    int b = pixels[i], g = pixels[i + 1], r = pixels[i + 2];
                    if (g > 160 && g * 10 > r * 12 && g * 10 > b * 13) { count++; sumX += x; sumY += y; }
                }
            bool found = count > 300 * scale * scale;
            if (found) LastMarker = new Point((int)(sumX / count), (int)(sumY / count));
            return found;
        }

        /// <summary>Verdana yazısının sıkı maskesi.</summary>
        static bool[,] Render(string text, int size, bool bold = false)
        {
            using (var bmp = new Bitmap(size * (text.Length + 2), size * 2))
            using (var g = Graphics.FromImage(bmp))
            using (var font = new Font("Verdana", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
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
        static int Recognize(Bitmap frame, Rectangle glyph, Bitmap digits)
        {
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
    }
}
