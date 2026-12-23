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
            // Önce piksel olduğu gibi (oyun arayüzü çoğu çözünürlükte aynı piksel boyutunda kalır); eşleşme yoksa ve çözünürlük
            // 1080p değilse arayüz ölçeklenmiş olabilir: yazı 1080p boyutuna getirilip yeniden denenir.
            var area = LevelBrightness(frame, 1.0);
            int? level = MatchLevel(area);
            double sc = UiSpace.Scale();
            if (!level.HasValue) DumpLevelArea(frame, null, "okunamadı: " + LastLevelTrace);
            if (level.HasValue || Math.Abs(sc - 1) < 0.01) return level;
            string native = LastLevelTrace;
            level = MatchLevel(LevelBrightness(frame, sc));
            LastLevelTrace = "ölçeksiz: " + native + " | ölçekli(" + sc.ToString("0.00") + "): " + LastLevelTrace;
            return level;
        }

        /// <summary>
        /// Sol üstteki 90x40 alanın parlaklık haritası (0-1). İkili (yazı/değil) yerine kademeli tutulur: oyun yazısı bazı
        /// bilgisayarlarda yumuşatılmış/farklı kontrastla çiziliyor, ikili eşik 6 ile 5 gibi rakamları karıştırıyordu.
        /// scale != 1 ise alan o oranda büyütülüp 90x40'a indirgenir.
        /// </summary>
        static float[,] LevelBrightness(Bitmap frame, double scale)
        {
            var area = new float[90, 40];
            Bitmap source = frame; bool owned = false;
            if (Math.Abs(scale - 1) >= 0.01)
            {
                int cw = Math.Min(frame.Width, (int)Math.Ceiling(90 * scale)), ch = Math.Min(frame.Height, (int)Math.Ceiling(40 * scale));
                using (var crop = frame.Clone(new Rectangle(0, 0, cw, ch), System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                {
                    source = new Bitmap(90, 40); owned = true;
                    using (var g = Graphics.FromImage(source))
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                        g.DrawImage(crop, new Rectangle(0, 0, 90, 40), 0, 0, (float)(90 * scale), (float)(40 * scale), GraphicsUnit.Pixel);
                    }
                }
            }
            try
            {
                for (int y = 0; y < 40 && y < source.Height; y++)
                    for (int x = 0; x < 90 && x < source.Width; x++)
                    {
                        var c = source.GetPixel(x, y);
                        // Yazı açık sarı/beyaz (~570+), arka plan koyu/orta (~<330): aradaki değerler kademeli.
                        area[x, y] = Math.Max(0f, Math.Min(1f, (c.R + c.G + c.B - 330) / 240f));
                    }
            }
            finally { if (owned) source.Dispose(); }
            return area;
        }

        static int? MatchLevel(float[,] area)
        {
            const int width = 40, height = 8, digitsStart = 12; // "Lv" 12 sütun; oyundaki 'v' 1 px farklı, karşılaştırılmaz
            int best = 0; double bestCost = double.MaxValue, secondCost = double.MaxValue;

            for (int level = 1; level <= 83; level++)
            {
                bool[,] mask = LevelMask(level);
                // Tüm adaylar aynı genişlikte (2 rakamlık) karşılaştırılır: kısa aday daha az sütun karşılaştırıp ucuza çıkmasın
                // ("Lv5", "Lv54"ün başıyla eşleşmesin). Oyuncu adı en erken 3. rakam yerinden sonra başlar.
                const int end = 12 + 2 * 7 + 1;
                double cost = double.MaxValue;
                for (int top = 4; top <= 28; top++)
                    for (int left = 16; left <= 50; left++)
                    {
                        double sum = 0;
                        for (int y = 0; y < height && sum < cost; y++)
                            for (int x = 0; x < end && x < width; x += x == 4 ? digitsStart - 4 : 1) // 'L' hizayı tutar
                                sum += Math.Abs(area[left + x, top + y] - (mask[x, y] ? 1f : 0f));
                        cost = Math.Min(cost, sum);
                    }
                if (cost < bestCost) { secondCost = bestCost; bestCost = cost; best = level; }
                else secondCost = Math.Min(secondCost, cost);
            }
            LastLevelTrace = "en iyi=Lv" + best + " maliyet=" + bestCost.ToString("0.0") + " sonraki maliyet=" + secondCost.ToString("0.0");
            // Yanlış seviye okumak okumamaktan kötü: emin değilsek null döner, kullanıcı elle girer.
            return bestCost <= LevelMaxCost && secondCost - bestCost >= LevelMinMargin ? best : (int?)null;
        }

        const double LevelMaxCost = 14, LevelMinMargin = 2;

        /// <summary>Son Level() okumasının en iyi adayı ve ikinci adaya göre farkı (teşhis logu için).</summary>
        public static string LastLevelTrace = "";

        /// <summary>
        /// 1..83 için "LvNN" yazısının maskeleri (Verdana 11 px, 1920x1080 kayıtla üretilip koda gömüldü). Çalışma anında sistemin
        /// Verdana çizimine bağlı kalınmaz: başka bilgisayarda yazı tipi/çizim farkı 51/61 gibi karışıklık yaratabilir.
        /// Her seviye 40 sütun; sütun başına 1 bayt (bit y = satır y).
        /// </summary>
        const string LevelMasksBase64 = "/4CAgIAADDDAMAwAAIKC/4CAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAMKhkYmGAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAEKBiYl2AAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAMCgkIv8gAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAE+JiYlxAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHyKiYlwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAAHBMQ0DAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHaJiYl2AAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAA6RkVE+AAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAIKC/4CAAAB+gYGBfgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAIKC/4CAAACCgv+AgAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAIKC/4CAAADCoZGJhgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAIKC/4CAAABCgYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAIKC/4CAADAoJCL/IAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAIKC/4CAAABPiYmJcQAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAIKC/4CAAAB8iomJcAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAIKC/4CAAAABwTENAwAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAIKC/4CAAAB2iYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAIKC/4CAAAAOkZFRPgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAMKhkYmGAAB+gYGBfgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAMKhkYmGAACCgv+AgAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAMKhkYmGAADCoZGJhgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAMKhkYmGAABCgYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAMKhkYmGADAoJCL/IAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAMKhkYmGAABPiYmJcQAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAMKhkYmGAAB8iomJcAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAMKhkYmGAAABwTENAwAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAMKhkYmGAAB2iYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAMKhkYmGAAAOkZFRPgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAEKBiYl2AAB+gYGBfgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAEKBiYl2AACCgv+AgAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAEKBiYl2AADCoZGJhgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAEKBiYl2AABCgYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAEKBiYl2ADAoJCL/IAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAEKBiYl2AABPiYmJcQAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAEKBiYl2AAB8iomJcAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAEKBiYl2AAABwTENAwAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAEKBiYl2AAB2iYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAEKBiYl2AAAOkZFRPgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAMCgkIv8gAAB+gYGBfgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAMCgkIv8gAACCgv+AgAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAMCgkIv8gAADCoZGJhgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAMCgkIv8gAABCgYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAMCgkIv8gADAoJCL/IAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAMCgkIv8gAABPiYmJcQAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAMCgkIv8gAAB8iomJcAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAMCgkIv8gAAABwTENAwAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAMCgkIv8gAAB2iYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAMCgkIv8gAAAOkZFRPgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAE+JiYlxAAB+gYGBfgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAE+JiYlxAACCgv+AgAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAE+JiYlxAADCoZGJhgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAE+JiYlxAABCgYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAE+JiYlxADAoJCL/IAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAE+JiYlxAABPiYmJcQAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAE+JiYlxAAB8iomJcAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAE+JiYlxAAABwTENAwAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAE+JiYlxAAB2iYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAE+JiYlxAAAOkZFRPgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHyKiYlwAAB+gYGBfgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHyKiYlwAACCgv+AgAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHyKiYlwAADCoZGJhgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHyKiYlwAABCgYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHyKiYlwADAoJCL/IAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHyKiYlwAABPiYmJcQAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHyKiYlwAAB8iomJcAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHyKiYlwAAABwTENAwAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHyKiYlwAAB2iYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHyKiYlwAAAOkZFRPgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAAHBMQ0DAAB+gYGBfgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAAHBMQ0DAACCgv+AgAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAAHBMQ0DAADCoZGJhgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAAHBMQ0DAABCgYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAAHBMQ0DADAoJCL/IAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAAHBMQ0DAABPiYmJcQAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAAHBMQ0DAAB8iomJcAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAAHBMQ0DAAABwTENAwAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAAHBMQ0DAAB2iYmJdgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAAHBMQ0DAAAOkZFRPgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHaJiYl2AAB+gYGBfgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHaJiYl2AACCgv+AgAAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHaJiYl2AADCoZGJhgAAAAAAAAAAAAAAAAAAAA==,/4CAgIAADDDAMAwAAHaJiYl2AABCgYmJdgAAAAAAAAAAAAAAAAAAAA==";
        static bool[][,] levelMasks;

        static bool[,] LevelMask(int level)
        {
            if (levelMasks == null)
            {
                var parts = LevelMasksBase64.Split(',');
                var all = new bool[parts.Length][,];
                for (int l = 0; l < parts.Length; l++)
                {
                    byte[] bytes = Convert.FromBase64String(parts[l]);
                    var m = new bool[40, 8];
                    for (int x = 0; x < 40; x++) for (int y = 0; y < 8; y++) m[x, y] = (bytes[x] & (1 << y)) != 0;
                    // Oyunun '6'sı sistem Verdana çiziminden 2 piksel farklı (başka bilgisayarın karesinden ölçüldü): 51/61 karışıyordu.
                    int lv = l + 1;
                    if (lv >= 10 && lv / 10 == 6) ApplyGameSix(m, 13);
                    if (lv % 10 == 6 && lv >= 10) ApplyGameSix(m, 19);
                    all[l] = m;
                }
                levelMasks = all;
            }
            return levelMasks[level - 1];
        }

        /// <summary>Oyunun '6' rakamı (5x8): .###. / #.... / #.... / ####. / #...# / #...# / #...# / .###. ; box = rakamın sol sütunu.</summary>
        static void ApplyGameSix(bool[,] m, int box)
        {
            string[] rows = { ".###.", "#....", "#....", "####.", "#...#", "#...#", "#...#", ".###." };
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 5; x++) m[box + x, y] = rows[y][x] == '#';
        }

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

        /// <summary>Son Position() okumasının nedeni (teşhis logu için).</summary>
        public static string LastPositionTrace = "";

        const int PositionFontPx = 10; // kayıtta konum yazısı Verdana 9-10 px ile eşleşti (7 px yüksek rakamlar)
        const string PositionFont = "Verdana";
        static List<Bitmap> digitTemplates;
        static List<Rectangle> digitBoxes;

        static void BuildDigitTemplates()
        {
            if (digitTemplates != null) return;
            var bitmaps = new List<Bitmap>(); var boxes = new List<Rectangle>();
            for (int d = 0; d <= 9; d++)
            {
                var bmp = new Bitmap(24, 24);
                using (var g = Graphics.FromImage(bmp))
                using (var font = new Font(PositionFont, PositionFontPx, GraphicsUnit.Pixel))
                {
                    g.Clear(Color.Black);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
                    g.DrawString(d.ToString(), font, Brushes.White, 2, 2, StringFormat.GenericTypographic);
                }
                int left = 24, top = 24, right = -1, bottom = -1;
                for (int y = 0; y < 24; y++)
                    for (int x = 0; x < 24; x++)
                        if (IsInk(bmp.GetPixel(x, y))) { left = Math.Min(left, x); top = Math.Min(top, y); right = Math.Max(right, x); bottom = Math.Max(bottom, y); }
                bitmaps.Add(bmp); boxes.Add(Rectangle.FromLTRB(left, top, right + 1, bottom + 1));
            }
            digitBoxes = boxes; digitTemplates = bitmaps;
        }

        /// <summary>
        /// Sol üstteki "Karus 1045, 986" konum yazısı (HP/MP çubuklarının altı). Etiket (ülke adı) atlanır, sağdan
        /// ayrılan rakamlar okunur. Emin değilse null; neden <see cref="LastPositionTrace"/> içinde.
        /// </summary>
        public static Point? Position(Bitmap frame)
        {
            BuildDigitTemplates();
            double s = UiSpace.Scale();
            var band = UiSpace.TopLeft(frame.Size, new Rectangle(52, 75, 125, 16)); // sol üste tutunur
            var glyphs = Glyphs(frame, band);
            if (glyphs.Count < 6) { LastPositionTrace = "konum yazısı bulunamadı (karakter=" + glyphs.Count + ", bölge=" + band + ")"; return null; }
            // Etiket ("Karus") ile sayı arasındaki boşluk en büyüğü (~7 px); virgülden sonraki boşluk daha dar (~3 px).
            int first = 0, widest = 0;
            for (int i = 0; i + 1 < glyphs.Count; i++)
            {
                int gap = glyphs[i + 1].X - glyphs[i].Right;
                if (gap >= 5 * s && gap > widest) { widest = gap; first = i + 1; }
            }
            string text = "";
            for (int i = first; i < glyphs.Count; i++)
            {
                var glyph = glyphs[i];
                if (glyph.Height <= 5 * s && glyph.Width <= 3 * s) { text += ","; continue; }
                double[] shape = Shape(frame, glyph);
                int best = -1; double bestScore = 0.30;
                for (int d = 0; d <= 9; d++)
                {
                    double[] t = Shape(digitTemplates[d], digitBoxes[d]);
                    double sum = 0;
                    for (int k = 0; k < GlyphWidth * GlyphHeight; k++) sum += Math.Abs(shape[k] - t[k]);
                    double score = sum / (GlyphWidth * GlyphHeight) + Math.Abs(shape[GlyphWidth * GlyphHeight] - t[GlyphWidth * GlyphHeight]) * 0.3;
                    if (score < bestScore) { bestScore = score; best = d; }
                }
                if (best < 0) { LastPositionTrace = "rakam tanınmadı: kutu=" + glyph + " metin='" + text + "'"; return null; }
                text += best;
            }
            var parts = text.Split(',');
            int x, y;
            if (parts.Length == 2 && int.TryParse(parts[0], out x) && int.TryParse(parts[1], out y)) { LastPositionTrace = "okundu: " + text; return new Point(x, y); }
            LastPositionTrace = "biçim anlaşılamadı: '" + text + "'";
            return null;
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
        /// Seçili hedefin adı, ekranın üst ortasındaki can çubuğunun üstünde yeşil yazıyla görünür (canavar ekranın kenarında ya da
        /// başka şeylerin arkasında olsa da). Yazıyı verilen ada göre eşler; aranan ad değilse false.
        /// </summary>
        public static bool IsTargeted(Bitmap frame, string name)
        {
            return TargetBanner(frame, name); // bant yoksa/başka adsa seçili değil
        }

        /// <summary>
        /// Üst ortadaki hedef adı bandı: yazı canavarın seviyesine göre yeşil/beyaz/sarı olabilir ama hep koyu konturludur.
        /// Koyu pikselli sütunların kapsadığı genişlik, Verdana kalın yazının ölçülen genişliğiyle (kalibrasyon katsayısıyla)
        /// karşılaştırılır; iki ad arasındaki fark ~%12 olduğundan ad ayırt edilir. Ayrıca can çubuğu görünür olmalı.
        /// </summary>
        static bool TargetBanner(Bitmap frame, string name)
        {
            LastBannerWidth = 0;
            double sc = UiSpace.Scale();
            if (TargetHealth(frame) == null) return false; // can çubuğu yok: hedef seçili değil
            var strip = UiSpace.TopCenter(frame.Size, new Rectangle(780, 8, 360, 20));
            int x0 = strip.X, x1 = strip.Right, y0 = strip.Y, y1 = strip.Bottom;
            var pixels = Vision.Pixels(frame);
            int stride = frame.Width * 3, min = int.MaxValue, max = -1;
            for (int x = x0; x < x1; x++)
            {
                int c = 0;
                for (int y = y0; y < y1; y++)
                {
                    int i = y * stride + x * 3;
                    if (pixels[i] + pixels[i + 1] + pixels[i + 2] < 110) c++;
                }
                if (c >= 2) { if (x < min) min = x; if (x > max) max = x; }
            }
            if (max < 0) return false;
            double width = (max - min + 1) / sc;
            LastBannerWidth = width;
            double center = ((min + max) / 2.0 - frame.Width / 2.0) / sc + 960; // 1920 kayıt koordinatında
            if (Math.Abs(center - 952) > 40) return false;

            double expected;
            using (var bmp = new Bitmap(8, 8))
            using (var g = Graphics.FromImage(bmp))
            using (var font = new Font("Verdana", 11, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.PageUnit = GraphicsUnit.Pixel;
                expected = g.MeasureString(name, font, 10000, StringFormat.GenericTypographic).Width * BannerFactor;
            }
            return Math.Abs(width - expected) <= expected * 0.035;
        }

        /// <summary>Ölçülen bant genişliği / Verdana-kalın-11px genişliği (iki farklı ad ve kareyle ölçüldü: 1,070 ve 1,072).</summary>
        const double BannerFactor = 1.071;
        public static double LastBannerWidth;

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
