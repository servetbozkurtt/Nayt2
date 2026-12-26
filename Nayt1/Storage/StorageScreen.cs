using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>
    /// Envanter, VIP deposu ve Magic Bag pencereleri: açma/kapama, yerini bulma, yuvaları okuma.
    /// Neyin taşınacağını bilmez; onu ItemRules söyler, işi WarehouseTransfer / MagicBagTransfer / TrashDisposer yapar.
    /// </summary>
    public class StorageScreen
    {
        readonly Game game;
        readonly Action<string> log;
        readonly Keys inventoryKey;
        readonly WindowFinder windows;

        /// <summary>Pencerelerin son bulunan yeri ve ölçeği.</summary>
        public Match Inventory, Warehouse;

        public StorageScreen(Game game, Keys inventoryKey, WindowFinder windows, Action<string> log)
        {
            this.game = game; this.inventoryKey = inventoryKey; this.windows = windows; this.log = log;
        }

        /// <summary>
        /// Opens the inventory window.
        /// </summary>
        public void OpenInventory()
        {
            while (true)
                try { OpenInventoryOnce(); return; }
                catch (Game.PlanChangedException) { } // beklerken kullanıcı envanteri açmış/kapatmış olabilir: yeniden bak
        }

        void OpenInventoryOnce()
        {
            int plan = game.Pauses;
            if (Find("inventory") != null) { DevLog.Write("Depo", "OpenInventory: zaten açık, tuşa basılmadı."); return; }
            // I tuşu aç/kapa yapar: açık envanteri yanlışlıkla kapatmamak için basmadan önce bir kez daha bak.
            game.Wait(60);
            if (Find("inventory") != null) { DevLog.Write("Depo", "OpenInventory: ikinci kontrolde açık bulundu, tuşa basılmadı."); return; }
            DevLog.Write("Depo", "OpenInventory: iki kontrolde de kapalı, " + inventoryKey + " basılıyor.");
            Chat.Close(game);
            game.WithPlan(plan, () => game.Press(inventoryKey));
            WaitFor("inventory", true);
        }

        /// <summary>
        /// Closes the inventory window.
        /// </summary>
        public void CloseInventory()
        {
            if (Find("inventory") == null) { DevLog.Write("Depo", "CloseInventory: zaten kapalı."); return; }
            DevLog.Write("Depo", "CloseInventory: kapatma düğmesine tıklanıyor.");
            ClickToClose("inventory", () => Inv(Layout.CloseInventory));
        }

        /// <summary>
        /// Kapatma düğmesine tıklar; pencere kapanmazsa (fare oynatıldı, oyun tıklamayı yuttu) en fazla 3 kez dener.
        /// </summary>
        public void ClickToClose(string window, Func<Point> button)
        {
            for (int attempt = 1; ; attempt++)
            {
                game.Click(button());
                try { WaitFor(window, false, 25); return; }
                catch (InvalidOperationException) when (attempt < 3)
                {
                    DevLog.Write("Depo", window + " kapanmadı (deneme " + attempt + "/3), düğmeye tekrar tıklanıyor.");
                }
            }
        }

        public Point Inv(Point recorded) { return Layout.Map(recorded, Layout.InventoryTitle, Inventory); }
        public Point Ware(Point recorded) { return Layout.Map(recorded, Layout.WarehouseTitle, Warehouse); }

        /// <summary>Verilen ekran noktalarındaki yuvalardan boş olanların sayısı.</summary>
        public static int CountEmpty(Bitmap frame, IEnumerable<Point> slots, double scale)
        {
            return slots.Count(s => { using (var i = Vision.Icon(frame, s, scale)) return Vision.IsEmpty(i); });
        }

        /// <summary>
        /// Magic Bag paneli envanterin solunda açılıp kapanır. Kapalıyken bag yuvalarının yerinde oyun sahnesi görünür ve "dolu"
        /// sanılırdı: bag'lere bakmadan önce panel açılır. Açılamazsa false.
        /// </summary>
        public bool OpenBagPanel()
        {
            int plan = game.Pauses;
            for (int attempt = 1; attempt <= 4; attempt++)
            {
                if (plan != game.Pauses) { plan = game.Pauses; OpenInventory(); attempt = 1; } // beklerken envanter kapanmış olabilir
                bool? open;
                using (var frame = Snapshot(150)) open = BagPanelOpen(frame, Inventory);
                DevLog.Write("Depo", "Magic Bag paneli: " + (open == null ? "ok okunamadı" : open.Value ? "açık" : "kapalı") + " (deneme " + attempt + "/4)");
                if (plan != game.Pauses) continue;
                if (open == true) return true;
                if (open == false) game.Click(Inv(Layout.BagPanelArrow));
                game.Wait(250);
            }
            log("Magic Bag paneli açılamadı: Magic Bag'lere bakılmadı.");
            return false;
        }

        /// <summary>İmleci park edip kısa bekledikten sonra tam kare alır.</summary>
        public Bitmap Snapshot(int settleMs) { int plan; return Snapshot(settleMs, out plan); }

        /// <summary>plan: karenin alındığı andaki bekleme sayısı; kareye göre yapılacak girdi WithPlan ile bununla gönderilir.</summary>
        public Bitmap Snapshot(int settleMs, out int plan)
        {
            while (true)
            {
                plan = game.Pauses;
                game.Park();
                game.Wait(settleMs);
                var frame = game.Capture();
                if (plan == game.Pauses) return frame;
                frame.Dispose(); // beklerken imleç bir yuvanın üstüne gelmiş olabilir
            }
        }

        /// <summary>Çanta yuvalarından koşulu sağlayanları sayar (tek ekran karesi üzerinden).</summary>
        public int CountSlots(Func<Bitmap, bool> condition)
        {
            int before = game.Pauses;
            var frame = Snapshot(120);
            if (before != game.Pauses) { frame.Dispose(); OpenInventory(); frame = Snapshot(120); } // beklerken kapanmış olabilir
            using (frame)
                return Layout.InventorySlots.Count(s => { using (var i = Vision.Icon(frame, Inv(s), Inventory.Scale)) return condition(i); });
        }

        /// <summary>
        /// Reads an icon from a slot.
        /// </summary>
        /// <param name="slot">The slot point.</param>
        /// <param name="scale">Scale factor.</param>
        /// <returns>The bitmap.</returns>
        public Bitmap Read(Point slot, double scale)
        {
            using (var frame = Snapshot(100)) return Vision.Icon(frame, slot, scale);
        }

        /// <summary>
        /// Checks if an item is empty after transfer.
        /// </summary>
        /// <param name="slot">The slot point.</param>
        /// <param name="scale">Scale factor.</param>
        /// <returns>True if the slot is empty.</returns>
        public bool Left(Point slot, double scale, int waitMs = 250)
        {
            game.Wait(waitMs);
            using (var after = Read(slot, scale)) return Vision.IsEmpty(after);
        }

        /// <summary>
        /// Finds a window by name.
        /// </summary>
        /// <param name="window">The window name to find.</param>
        /// <param name="searchEverywhere">Whether to search everywhere.</param>
        /// <returns>The match, or null.</returns>
        public Match? Find(string window, bool searchEverywhere = false)
        {
            using (var frame = game.Capture())
            {
                // Tüm bölgeyi taramak ~2,3 sn sürüyor; yalnızca istenirse yapılır.
                var match = windows.Find(frame, window, (size, scales) => HintArea(size, window, scales), searchEverywhere);
                if (match != null && window == "inventory") Inventory = match.Value;
                return match;
            }
        }

        /// <summary>
        /// Pencerenin olması beklenen dar bölge (tam arama 2-3 sn sürüyor, bu ~0.1 sn). Arayüz sağ kenara göre
        /// yerleşiyor: x = ekran genişliği - (1920 - kayıtlı x) * ölçek, y = kayıtlı y * ölçek. Pencere açılırken
        /// kayarak geldiği için yatayda geniş (±100 px), dikeyde dar tutuldu. Bulunamazsa tam aramaya düşülür.
        /// </summary>
        static Rectangle HintArea(Size frame, string window, double[] scales)
        {
            var title = Layout.TitleOf(window);
            Rectangle area = Rectangle.Empty;
            foreach (double s in scales)
            {
                var hint = new Point(frame.Width - (int)Math.Round((ResolutionContext.BaseResolution.Width - title.X) * s), (int)Math.Round(title.Y * s));
                var box = new Rectangle(hint.X - (int)(100 * s), hint.Y - (int)(40 * s), (int)(200 * s) + 1, (int)(80 * s) + 1);
                area = area.IsEmpty ? box : Rectangle.Union(area, box);
            }
            return area;
        }

        /// <summary>
        /// Waits for a window to appear or disappear.
        /// </summary>
        /// <param name="window">The window name to wait for.</param>
        /// <param name="visible">Whether to wait for the window to be visible.</param>
        /// <returns>The match when condition is met.</returns>
        /// <exception cref="InvalidOperationException">When the window state doesn't change as expected.</exception>
        public Match? WaitFor(string window, bool visible, int tries = 50)
        {
            DevLog.Write("Depo", "WaitFor(" + window + ", görünür=" + visible + ") başladı");
            var waited = System.Diagnostics.Stopwatch.StartNew();
            game.Park();
            Point? previous = null;
            for (int i = 0; i < tries; i++)
            {
                game.Wait(60);
                // Dar bölge yeter (pencere kayarken bile bölge içinde); tüm bölge taraması (~2,3 sn) yalnızca 2 sn sonra.
                var match = Find(window, visible && i >= 33);
                if (!visible && match == null)
                {
                    DevLog.Write("Depo", "WaitFor(" + window + ") kapandı: deneme=" + (i + 1) + " süre=" + waited.ElapsedMilliseconds + " ms");
                    return null;
                }
                if (visible && match != null)
                {
                    // Pencere kayarak açılıyor (envanter 1713/1719'dan 1665'e oturuyor): iki ölçüm aynı yerde olmadan kullanma.
                    if (previous != null && previous.Value == match.Value.At)
                    {
                        DevLog.Write("Depo", "WaitFor(" + window + ") yerine oturdu: konum=" + match.Value.At + " deneme=" + (i + 1) + " süre=" + waited.ElapsedMilliseconds + " ms");
                        return match;
                    }
                    if (previous != null) DevLog.Write("Depo", "WaitFor(" + window + ") pencere hâlâ hareket ediyor: " + previous.Value + " -> " + match.Value.At);
                    previous = match.Value.At;
                }
                else previous = null;
            }
            DevLog.Write("Depo", "WaitFor(" + window + ") ZAMAN AŞIMI: " + tries + " deneme, süre=" + waited.ElapsedMilliseconds + " ms");
            Diagnose(window);
            throw new InvalidOperationException("Beklenen ekran görülmedi: " + window + (visible ? " açılmadı." : " kapanmadı."));
        }

        /// <summary>Bulunamayınca: kare boyutunu ve beklenen yerdeki eşleşme farkını logla, kareyi diske kaydet.</summary>
        void Diagnose(string window)
        {
            try
            {
                using (var frame = game.Capture())
                {
                    var title = window == "inventory" ? Layout.InventoryTitle : Layout.WarehouseTitle;
                    var parts = Finder.Scales(frame.Size).Select(s => s.ToString("0.###") + ":" + Finder.ScoreAt(frame, window, s, title).ToString("0.#")).ToArray();
                    log(Finder.LastTrace + " | Teşhis " + window + ": kare " + frame.Width + "x" + frame.Height + ", beklenen yerde fark (ölçek:fark) " + string.Join(" ", parts));
                    frame.Save(System.IO.Path.Combine(Application.StartupPath, "debug_" + window + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch (Exception ex) { log("Teşhis alınamadı: " + ex.Message); }
        }

        /// <summary>Panel okunun yönü: ► açık, ◄ kapalı, ok yoksa null. Üçgenin geniş kenarı hangi yandaysa ok öbür yanı gösterir.</summary>
        public static bool? BagPanelOpen(Bitmap frame, Match inventory)
        {
            Point center = Layout.Map(Layout.BagPanelArrow, Layout.InventoryTitle, inventory);
            var area = new Rectangle(center.X - 6, center.Y - 9, 13, 19);
            area.Intersect(new Rectangle(Point.Empty, frame.Size));
            if (area.Width < 13 || area.Height < 19) return null;
            var px = Vision.Pixels(frame, area);
            var column = new int[area.Width]; int total = 0, first = -1, last = -1;
            for (int x = 0; x < area.Width; x++)
            {
                for (int y = 0; y < area.Height; y++)
                {
                    int i = (y * area.Width + x) * 3;
                    if (px[i + 1] > 150 && px[i + 2] > 150) column[x]++; // sarı/beyaz ok, kırmızı zemin
                }
                if (column[x] == 0) continue;
                total += column[x]; last = x; if (first < 0) first = x;
            }
            if (total < 8 || last - first < 2) return null;
            int left = column[first] + column[first + 1], right = column[last] + column[last - 1];
            return left == right ? (bool?)null : left > right;
        }
    }
}
