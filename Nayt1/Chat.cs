using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>
    /// Oyunun sohbet yazma satırı. Açıkken bütün tuşlar (I, W, R...) sohbete yazılır, oyun tepki vermez. Enter açar;
    /// kullanıcı açık bırakmış olabilir. Satır, başındaki kanal düğmesinden (turuncu çerçeve, içinde beyaz harf) tanınır.
    /// </summary>
    public static class Chat
    {
        const int Border = 4;          // çerçeve kalınlığı: harf kanala göre değiştiği için ortası karşılaştırılmaz
        const double MaxDifference = 22;
        const int Erase = 20;

        /// <summary>Yazma satırı açık mı? Sohbet paneli ekranın sol altındadır; yeri/boyu değişebildiği için bölge taranır.</summary>
        public static bool IsOpen(Bitmap frame)
        {
            var area = Area(frame.Size);
            var px = Vision.Pixels(frame, area);
            foreach (double scale in Finder.Scales(frame.Size))
                using (var t = Finder.Template("chat_input", scale))
                    if (Search(px, area.Size, Vision.Pixels(t), t.Size, (int)Math.Round(Border * scale))) return true;
            return false;
        }

        static Rectangle Area(Size screen) { return new Rectangle(0, screen.Height * 7 / 10, screen.Width / 2, screen.Height - screen.Height * 7 / 10); }

        /// <summary>Panelin sol sütununda aynı çerçeveli düğmeler alt alta durur; yazma satırının düğmesi ise tektir.</summary>
        static bool Search(byte[] hay, Size size, byte[] needle, Size t, int border)
        {
            int compared = t.Width * t.Height - (t.Width - 2 * border) * (t.Height - 2 * border);
            double limit = MaxDifference * compared * 3;
            var frames = new System.Collections.Generic.List<Point>();
            var letters = new System.Collections.Generic.List<Point>();
            for (int y = 0; y + t.Height <= size.Height; y++)
                for (int x = 0; x + t.Width <= size.Width; x++)
                {
                    long sum = 0; int white = 0, gold = 0;
                    for (int ty = 0; ty < t.Height && sum <= limit; ty++)
                        for (int tx = 0; tx < t.Width; tx++)
                        {
                            int i = ((y + ty) * size.Width + x + tx) * 3;
                            if (tx >= border && ty >= border && tx < t.Width - border && ty < t.Height - border)
                            {
                                if (hay[i] > 170 && hay[i + 1] > 170 && hay[i + 2] > 170) white++;
                                else if (hay[i + 2] > 150 && hay[i] < 90) gold++; // sayfa okları (◄ ►) aynı çerçevede, altın renkli
                                continue;
                            }
                            int j = (ty * t.Width + tx) * 3;
                            sum += Math.Abs(hay[i] - needle[j]) + Math.Abs(hay[i + 1] - needle[j + 1]) + Math.Abs(hay[i + 2] - needle[j + 2]);
                        }
                    if (sum > limit) continue;
                    frames.Add(new Point(x, y));
                    if (white >= 6 && gold < 6) letters.Add(new Point(x, y));
                }
            return letters.Exists(a => !frames.Exists(b => Math.Abs(a.X - b.X) <= 3 && Math.Abs(a.Y - b.Y) > t.Height / 2 && Math.Abs(a.Y - b.Y) < t.Height * 2));
        }

        /// <summary>Satır açıksa kapatır. Yazılı bir şey varsa önce silinir: Enter onu herkese gönderirdi. (Esc satırı kapatmıyor.)</summary>
        public static void Close(Game game)
        {
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                using (var frame = game.Capture()) if (!IsOpen(frame)) return;
                DevLog.Write("Sohbet", "Yazma satırı açık: tuşlar sohbete giderdi, siliniyor ve kapatılıyor (deneme " + attempt + "/3).");
                for (int i = 0; i < Erase; i++) game.Press(Keys.Back);
                game.Press(Keys.Enter);
                game.Wait(250);
            }
            DevLog.Write("Sohbet", "Yazma satırı kapatılamadı.");
        }
    }
}
