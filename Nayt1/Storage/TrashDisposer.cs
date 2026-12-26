using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>"Çöpe at" seçilen eşyaları oyundaki çöp kutusuna atar.</summary>
    public class TrashDisposer
    {
        readonly Game game;
        readonly StorageScreen screen;
        readonly ItemRules rules;
        readonly bool dryRun;
        readonly Action<string> log;
        /// <summary>Tetik eşiği: kapasite - mevcut ağırlık bu değere inince atılır.</summary>
        readonly double trashFree;

        public TrashDisposer(Game game, StorageScreen screen, ItemRules rules, bool dryRun, double trashFree, Action<string> log)
        {
            this.game = game; this.screen = screen; this.rules = rules; this.dryRun = dryRun; this.trashFree = trashFree; this.log = log;
        }

        /// <summary>
        /// Ağırlık kapasiteye yaklaştıysa (kapasite - mevcut &lt;= trashFree) "çöpe at" eşyalarını oyundaki gibi atar:
        /// eşyayı envanterdeki çöp kutusuna sürükler, çıkan pencerede Confirm'e basar. Ağırlık yeterince düşünce ya da atılacak eşya kalmayınca durur.
        /// all ise ağırlığa bakılmadan (ağırlık okunamasa da) işaretli eşyaların hepsi atılır.
        /// Ağırlık okunamazsa hiçbir şey atılmaz.
        /// </summary>
        public void Run(bool all)
        {
            if (!rules.HasTrash) return;
            for (int round = 1; round <= 30; round++)
            {
                string weight = "";
                if (!all)
                {
                    double current, capacity;
                    if (!ReadWeightStable(out current, out capacity)) { log("Ağırlık okunamadı (" + Weight.LastTrace + "): çöpe atma yapılmadı."); return; }
                    double free = capacity - current;
                    weight = " (ağırlık " + current.ToString("0.0") + "/" + capacity.ToString("0.0") + ", boş " + free.ToString("0.0") + ")";
                    DevLog.Write("Ağırlık", "Tur " + round + weight + " eşik=" + trashFree.ToString("0.0"));
                    if (free > trashFree) { if (round == 1) log("Ağırlık yeterli" + weight + ": çöpe atılmayacak."); return; }
                }

                screen.OpenInventory(); // tur arasında beklendiyse kapanmış olabilir
                Point? slot = null; int plan;
                using (var frame = screen.Snapshot(100, out plan))
                    foreach (var recorded in Layout.InventorySlots)
                    {
                        Point p = screen.Inv(recorded);
                        using (var icon = Vision.Icon(frame, p, screen.Inventory.Scale))
                            if (rules.IsTrash(icon)) { slot = p; break; }
                    }
                if (slot == null)
                {
                    DevLog.Write("Ağırlık", "Çantada çöpe atılacak eşya yok/kalmadı (tur " + round + ").");
                    if (!all) log("Ağırlık dolu" + weight + " ama çöpe atılacak eşya çantada kalmadı.");
                    return;
                }
                if (dryRun) { log("DENEME: " + slot.Value + " çöpe atılacaktı" + weight + "."); return; }
                try { if (!DestroyItem(slot.Value, plan)) return; }
                catch (Game.PlanChangedException)
                {
                    // Başka eşya yok edilmesin: pencere açıksa vazgeçilir, çantaya yeniden bakılır.
                    using (var frame = game.Capture()) if (DestroyConfirm(frame, screen.Inventory) != null) game.Press(Keys.Escape);
                    game.Wait(300);
                    log("Çöpe atmaya çantaya yeniden bakılarak devam ediliyor.");
                    continue;
                }
                log("Çöpe atıldı" + weight + ".");
            }
        }

        /// <summary>Üst üste iki aynı okuma gelene kadar bekler (envanter açılırken kayan yazıdan yanlış sayı okumamak için).</summary>
        bool ReadWeightStable(out double current, out double capacity)
        {
            current = capacity = 0;
            double lastCurrent = -1, lastCapacity = -1;
            for (int i = 0; i < 8; i++)
            {
                double c, k;
                bool ok;
                using (var frame = screen.Snapshot(i == 0 ? 100 : 80)) ok = Weight.TryRead(frame, screen.Inventory, out c, out k);
                if (ok && c == lastCurrent && k == lastCapacity) { current = c; capacity = k; return true; }
                if (ok) { lastCurrent = c; lastCapacity = k; } else { lastCurrent = lastCapacity = -1; }
            }
            try
            {
                using (var frame = game.Capture())
                {
                    var area = new Rectangle(screen.Inventory.At.X - 100, screen.Inventory.At.Y + 230, 260, 80);
                    area.Intersect(new Rectangle(Point.Empty, frame.Size));
                    using (var crop = frame.Clone(area, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                        crop.Save(System.IO.Path.Combine(Application.StartupPath, "debug_weight.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch (Exception ex) { DevLog.Write("Ağırlık", "debug_weight.png yazılamadı: " + ex.Message); }
            return false;
        }

        /// <summary>
        /// Eşyayı envanterdeki çöp kutusu yuvasına bırakıp yok eder. "Would you like to destroy this item?" penceresi, Confirm yazısı
        /// yerinde görülünce açılmış sayılır; görülmeden hiçbir yere tıklanmaz (savaş efektleri pencere sanılmasın).
        /// </summary>
        bool DestroyItem(Point slot, int plan)
        {
            Point bin = screen.Inv(Layout.TrashSlot);
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                game.WithPlan(plan, () => game.Drag(slot, bin));
                Point? confirm = null;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (confirm == null && watch.ElapsedMilliseconds < 1500)
                {
                    game.Wait(100);
                    using (var frame = game.Capture()) confirm = DestroyConfirm(frame, screen.Inventory);
                }
                DevLog.Write("Ağırlık", "Çöp kutusuna sürükleme " + attempt + "/2: " + slot + " -> " + bin + ", Confirm=" + (confirm == null ? "GÖRÜLMEDİ" : confirm.Value.ToString()) + " (" + watch.ElapsedMilliseconds + " ms)");
                if (confirm == null) continue;
                for (int click = 1; click <= 3; click++)
                {
                    game.WithPlan(plan, () => game.Click(confirm.Value, 150));
                    game.Park();
                    game.Wait(400);
                    using (var frame = game.Capture())
                        if (DestroyConfirm(frame, screen.Inventory) == null) return screen.Left(slot, screen.Inventory.Scale, 100);
                    DevLog.Write("Ağırlık", "Pencere hâlâ açık (Confirm tıklaması " + click + "/3).");
                }
                break;
            }
            SaveDebug("debug_destroy.png");
            using (var frame = game.Capture())
                if (DestroyConfirm(frame, screen.Inventory) != null) game.Press(Keys.Escape);
            log("Çöpe atılamadı: onay penceresi açılmadı ya da kapanmadı (debug_destroy.png).");
            return false;
        }

        /// <summary>"Destroy" penceresi açıksa Confirm düğmesinin ortası, değilse null.</summary>
        public static Point? DestroyConfirm(Bitmap frame, Match inventory)
        {
            // Yazının limon-yeşil rengi aranır.
            Point expected = Layout.Map(Layout.DestroyConfirm, Layout.InventoryTitle, inventory);
            double scale = inventory.Scale;
            int rx = (int)Math.Round(45 * scale), ry = (int)Math.Round(12 * scale);
            var area = new Rectangle(expected.X - rx, expected.Y - ry, rx * 2, ry * 2);
            area.Intersect(new Rectangle(Point.Empty, frame.Size));
            if (area.Width < 10 || area.Height < 10) return null;
            var px = Vision.Pixels(frame, area);
            int n = 0, left = int.MaxValue, right = -1; long sx = 0, sy = 0;
            for (int y = 0; y < area.Height; y++)
                for (int x = 0; x < area.Width; x++)
                {
                    int i = (y * area.Width + x) * 3;
                    int b = px[i], g = px[i + 1], r = px[i + 2];
                    if (!(g > 140 && g > r + 10 && b < 110)) continue;
                    n++; sx += x; sy += y; left = Math.Min(left, x); right = Math.Max(right, x);
                }
            if (n < 25 || right - left < 25 * scale) return null; // yazı ~45 px geniş
            return new Point(area.X + (int)(sx / n), area.Y + (int)(sy / n));
        }

        void SaveDebug(string name)
        {
            try { using (var f = game.Capture()) f.Save(System.IO.Path.Combine(Application.StartupPath, name), System.Drawing.Imaging.ImageFormat.Png); }
            catch (Exception ex) { DevLog.Write("Ağırlık", name + " yazılamadı: " + ex.Message); }
        }
    }
}
