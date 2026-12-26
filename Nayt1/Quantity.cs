using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>
    /// VIP'e yığın koyarken açılan "Please enter the quantity" kutusu: içindeki sayıyı okur, istenen adedi yazar, düğmelerine
    /// fareyle basar. Açılınca içinde yığının tamamı yazar; ilk rakam tuşu bunun yerine geçer.
    /// </summary>
    public class QuantityBox
    {
        // Confirm düğmesi şablonunun (quantity) sol üstüne göre.
        static readonly Size Text = new Size(31, -49), ConfirmOffset = new Size(48, 13), CancelOffset = new Size(155, 13);
        static readonly Point Buttons = new Point(1436, 280); // 1920x1080 kaydında Confirm düğmesinin sol üstü (VIP başlığıyla birlikte)
        const int MaxDigits = 5;

        const int MaxWideSearches = 1; // geniş arama saniyeler sürer; depolanamayan her eşyada yapılmasın

        readonly Game game;
        readonly Match warehouse;
        Match? found;
        Size? learned;      // kutu beklenmedik yerde bulunduysa: VIP penceresine göre yeri
        int wideSearches;
        bool seen;          // beklenen yerde en az bir kez görüldü: geniş aramaya gerek yok

        /// <summary>Bir aktarım boyunca aynı nesne kullanılır: öğrenilen yer sonraki eşyalarda geçerlidir.</summary>
        public QuantityBox(Game game, Match warehouse) { this.game = game; this.warehouse = warehouse; }

        /// <summary>Kutuyu düğmelerinden, VIP penceresine göre beklenen yerin çevresinde arar (hızlı); açık değilse null.</summary>
        public static Match? Find(Bitmap frame, Match warehouse, Size? offset = null)
        {
            var usual = offset ?? new Size((int)Math.Round((Buttons.X - Layout.WarehouseTitle.X) * warehouse.Scale), (int)Math.Round((Buttons.Y - Layout.WarehouseTitle.Y) * warehouse.Scale));
            var area = new Rectangle(warehouse.At + usual, Size.Empty);
            area.Inflate(8, 8);
            return Search(frame, new[] { warehouse.Scale }, area);
        }

        /// <summary>Kutu başka ekran düzeninde başka yerde açılabilir: ekranın üst bölümünün tamamında arar (yavaş).</summary>
        public static Match? FindAnywhere(Bitmap frame)
        {
            return Search(frame, Finder.Scales(frame.Size), new Rectangle(frame.Width / 4, 0, frame.Width - frame.Width / 4, frame.Height * 2 / 3));
        }

        /// <summary>Daha önce tıklanan düğme, kutu yeniden açıldığında parlak çiziliyor: Confirm'in iki hâline de bakılır.</summary>
        static Match? Search(Bitmap frame, double[] scales, Rectangle area)
        {
            return Finder.Window(frame, "quantity", scales, null, area) ?? Finder.Window(frame, "quantity_lit", scales, null, area);
        }

        static Point At(Match box, Size offset)
        {
            return new Point(box.At.X + (int)Math.Round(offset.Width * box.Scale), box.At.Y + (int)Math.Round(offset.Height * box.Scale));
        }

        /// <summary>Kutudaki sayı; emin olunamazsa null.</summary>
        public static int? Read(Bitmap frame, Match box)
        {
            int width = Digits.InputPitch * MaxDigits, height = Digits.InputHeight;
            var area = new Rectangle(At(box, Text), new Size((int)Math.Round(width * box.Scale), (int)Math.Round(height * box.Scale)));
            if (!new Rectangle(Point.Empty, frame.Size).Contains(area)) return null;
            float[,] ink;
            using (var crop = Vision.Resample(frame, area, new Size(width, height))) ink = Digits.Ink(crop, new Rectangle(0, 0, width, height), false);
            int value = 0, digits = 0;
            for (int left = 0; left < width; left += Digits.InputPitch)
            {
                if (Digits.Amount(ink, left, 0, Digits.Pitch - 1, height) < 3) break; // yazı bitti (son sütunda imleç olabilir)
                double cost, margin;
                int digit = Digits.BestInput(ink, left, out cost, out margin);
                if (cost > 6 || margin < 2) return null;
                value = value * 10 + digit; digits++;
            }
            return digits == 0 ? (int?)null : value;
        }

        public int? Read() { using (var frame = game.Capture()) return Read(frame, found.Value); }

        /// <summary>Adedi yazar ve okuyarak doğrular.</summary>
        public bool Type(int amount)
        {
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                if (attempt > 1) for (int i = 0; i < MaxDigits + 1; i++) game.Press(Keys.Back); // yarım yazılanı sil
                foreach (char c in amount.ToString()) { game.Press(Keys.D0 + (c - '0')); game.Wait(30); }
                game.Wait(120);
                int? shown = Read();
                DevLog.Write("Depo", "Miktar kutusuna " + amount + " yazıldı, okunan=" + (shown == null ? "?" : shown.ToString()) + " (deneme " + attempt + "/2)");
                if (shown == amount) return true;
            }
            return false;
        }

        /// <summary>Kutu açılana kadar kısa süre bekler.</summary>
        public bool WaitOpen()
        {
            for (int i = 0; i < 6; i++)
            {
                if (i > 0) game.Wait(100);
                using (var frame = game.Capture()) found = Find(frame, warehouse, learned);
                if (found != null) { seen = true; return true; }
            }
            if (learned == null && !seen && wideSearches++ < MaxWideSearches)
                using (var frame = game.Capture())
                {
                    found = FindAnywhere(frame);
                    if (found != null) learned = new Size(found.Value.At.X - warehouse.At.X, found.Value.At.Y - warehouse.At.Y);
                }
            return found != null;
        }

        /// <summary>Confirm'e basar; kutu kapanınca true. Kapanmazsa sonraki eşyaları engellemesin diye Cancel'a basar.</summary>
        public bool Confirm()
        {
            for (int click = 1; click <= 3; click++) if (Click(ConfirmOffset)) return true;
            DevLog.Write("Depo", "Miktar kutusu Confirm ile kapanmadı: Cancel'a basılıyor.");
            Cancel();
            return false;
        }

        public void Cancel()
        {
            for (int click = 1; click <= 3; click++) if (Click(CancelOffset)) return;
        }

        bool Click(Size button)
        {
            game.Click(At(found.Value, button), 100);
            game.Park();
            game.Wait(250);
            using (var frame = game.Capture()) return Search(frame, new[] { found.Value.Scale }, new Rectangle(found.Value.At.X - 2, found.Value.At.Y - 2, 5, 5)) == null;
        }

        /// <summary>
        /// Yuvanın sol altındaki adet yazısı tek başına "1" mi? Tek adet, miktar kutusu sorulmadan taşınır; üstte kalacak adet
        /// için tıklamadan önce bilinmesi gerekir. slot: yuvanın ortası.
        /// </summary>
        public static bool ShowsOne(Bitmap frame, Point slot, double scale)
        {
            var area = new Rectangle(slot.X - (int)Math.Round(20 * scale), slot.Y + (int)Math.Round(12 * scale), (int)Math.Round(12 * scale), (int)Math.Round(7 * scale));
            if (!new Rectangle(Point.Empty, frame.Size).Contains(area)) return false;
            byte[] px;
            using (var crop = Vision.Resample(frame, area, new Size(12, 7))) px = Vision.Pixels(crop);
            Func<int, int, bool> text = (x, y) =>
            {
                int i = (y * 12 + x) * 3; // beyaz ya da kırmızı (süreli eşya) yazı
                return px[i + 2] > 190 && (px[i] > 190 && px[i + 1] > 190 || px[i] < 80 && px[i + 1] < 80);
            };
            int next = 0;
            for (int y = 0; y < 7; y++)
            {
                if (!text(1, y)) return false;               // gövde
                if (y < 6 && text(3, y)) return false;       // gövdenin sağı boş
                for (int x = 5; x < 12; x++) if (text(x, y)) next++;
            }
            return text(0, 6) && text(2, 6) && next < 8;     // ayak; yanında ikinci rakam yok
        }
    }
}
