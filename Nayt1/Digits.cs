using System;
using System.Drawing;

namespace Nayt1
{
    /// <summary>
    /// Oyunun rakam yazısı. Oyun aynı rakamı her karede ve her PC'de birebir aynı piksellerle çizer; şablonlar kayıpsız oyun
    /// karelerinden kademeli (0-9 parlaklık) olarak alındı. Elle çizilmiş/ikili şablon kullanma: 5/6 gibi rakamlar karışıyor.
    /// Hücre 7 px geniştir; Large 8 satır (seviye, sohbet), Small 7 satır (konum, HP/MP, ağırlık).
    /// </summary>
    public static class Digits
    {
        public const int Pitch = 7;

        static readonly float[][,] Large = Parse(8, new[]
        {
            "0599800/0900540/4400070/4400080/4400080/4400070/0900540/0599800",
            "0007000/0797000/0007000/0007000/0007000/0007000/0007000/0799940",
            "0999800/2400540/0000240/1100720/1005400/0074001/0920000/4999991",
            "0999900/0400450/0000540/0079400/0000460/0000070/4200460/1999700",
            "0002900/0017900/0090900/0710900/5200900/7999992/0000900/0000900",
            "0999980/0900000/0900000/0999900/0000450/0000070/1100450/0999700",
            "0079930/0740000/2500000/4999910/4400270/4400090/0900270/0399900",
            "5999990/0000250/0000700/0002500/0009000/0045000/0090000/0560000",
            "0499900/2700450/2500250/0499700/0500440/5200090/4700270/0699900",
            "0699600/4500540/6200070/4500070/0799980/0000250/0000910/1899100"
        });

        static readonly float[][,] Small = Parse(7, new[]
        {
            "0499700/0900540/2600070/4400070/2600070/0900440/0499700",
            "0007000/0497000/0007000/0007000/0007000/0007000/0499910",
            "0999700/4200540/0000440/0002500/0056000/0920000/5999990",
            "0999900/2000440/0000720/0069400/0000460/5000450/2999700",
            "0004900/0045900/0450900/4500900/9999990/0000900/0000900",
            "0999960/0500000/0999700/0000450/0000070/4200540/2999600",
            "0079900/0740000/2700000/4999920/4400090/0700070/0299900",
            "6999700/0002500/0007000/0025000/0070000/0250000/0910000",
            "0699900/2700450/0900440/0499700/4400070/4700270/0699900",
            "0699700/4400440/4400070/0799970/0000250/0000900/0799000"
        });

        /// <summary>Yazma kutusu (miktar) yazısı: 9 satır, 8 px aralık; imleç 8. sütuna düştüğü için 7 sütun karşılaştırılır.</summary>
        public const int InputPitch = 8, InputHeight = 9;
        static readonly float[][,] Input = Parse(InputHeight, new[]
        {
            "0099940/0920092/2900065/4700047/4700047/4700047/2900065/0920092/0099940",
            "0004700/0499700/0004700/0004700/0004700/0004700/0004700/0004700/0499995",
            "0799940/0500092/0000074/0000092/0000750/0005700/0075000/0940000/2999997",
            "0799940/0500092/0000074/0000092/0009940/0000074/0000055/2400094/0999940",
            "0000950/0007950/0074450/0540450/5500450/7999999/0000450/0000450/0000450",
            "0599995/0540000/0540000/0540000/0599970/0000075/0000047/0500094/0999940",
            "0029990/0490000/0900000/2799970/4900077/4700029/2900029/0940075/0099950",
            "2999999/0000027/0000072/0000470/0000920/0004500/0009000/0055000/0290000",
            "0299950/0900074/2900055/0740090/0499950/2700075/4700047/2920075/0299950",
            "0099920/0900092/4500055/5500047/2900057/0499975/0000072/0000570/0599500"
        });

        static float[][,] Parse(int height, string[] glyphs)
        {
            var all = new float[10][,];
            for (int d = 0; d < 10; d++)
            {
                var rows = glyphs[d].Split('/');
                all[d] = new float[Pitch, height];
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < Pitch; x++) all[d][x, y] = (rows[y][x] - '0') / 9f;
            }
            return all;
        }

        /// <summary>
        /// Karedeki yazı bölgesinin mürekkebi (0 = zemin, 1 = yazı). white: yazı beyaz (en düşük kanala bakılır, renkli zemin elenir);
        /// değilse renkli yazı (en yüksek kanal). Şablonlar aynı ölçüyle üretildi.
        /// </summary>
        public static float[,] Ink(Bitmap frame, Rectangle area, bool white)
        {
            var px = Vision.Pixels(frame, area);
            var ink = new float[area.Width, area.Height];
            for (int y = 0; y < area.Height; y++)
                for (int x = 0; x < area.Width; x++)
                {
                    int i = (y * area.Width + x) * 3;
                    int v = white ? Math.Min(px[i], Math.Min(px[i + 1], px[i + 2])) : Math.Max(px[i], Math.Max(px[i + 1], px[i + 2]));
                    ink[x, y] = Math.Max(0f, Math.Min(1f, (v - 70) / 185f));
                }
            return ink;
        }

        /// <summary>Sol üstü (left, top) olan hücreye en çok benzeyen rakam. cost: toplam fark, margin: ikinci adayın ne kadar daha kötü olduğu.</summary>
        public static int Best(float[,] ink, int left, int top, bool large, out double cost, out double margin)
        {
            return Best(large ? Large : Small, ink, left, top, out cost, out margin);
        }

        /// <summary>Yazma kutusundaki rakam (yazı bölgenin en üst satırından başlar).</summary>
        public static int BestInput(float[,] ink, int left, out double cost, out double margin) { return Best(Input, ink, left, 0, out cost, out margin); }

        static int Best(float[][,] glyphs, float[,] ink, int left, int top, out double cost, out double margin)
        {
            int best = -1; double second = double.MaxValue; cost = double.MaxValue;
            // Üstüne yarı saydam pencere binince yazı soluklaşır: şablon hücrenin kendi en parlak pikseline göre kısılır.
            float peak = 0;
            for (int y = 0; y < glyphs[0].GetLength(1); y++) for (int x = 0; x < Pitch; x++) peak = Math.Max(peak, At(ink, left + x, top + y));
            if (peak < 0.4f) peak = 1; // hücrede yazı yok
            for (int d = 0; d < 10; d++)
            {
                double sum = Difference(ink, left, top, glyphs[d], peak) / peak;
                if (sum < cost) { second = cost; cost = sum; best = d; }
                else if (sum < second) second = sum;
            }
            margin = second - cost;
            return best;
        }

        /// <summary>Hücredeki toplam mürekkep (boş hücre ~0).</summary>
        public static double Amount(float[,] ink, int left, int top, int width, int height)
        {
            double sum = 0;
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) sum += At(ink, left + x, top + y);
            return sum;
        }

        static double Difference(float[,] ink, int left, int top, float[,] glyph, float peak)
        {
            double sum = 0;
            for (int y = 0; y < glyph.GetLength(1); y++)
                for (int x = 0; x < Pitch; x++) sum += Math.Abs(At(ink, left + x, top + y) - glyph[x, y] * peak);
            return sum;
        }

        static float At(float[,] ink, int x, int y)
        {
            return x >= 0 && y >= 0 && x < ink.GetLength(0) && y < ink.GetLength(1) ? ink[x, y] : 0f;
        }
    }
}
