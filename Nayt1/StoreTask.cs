using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>1920x1080 kayıttaki noktalar (tests/fixtures/1.mp4). Ekranda bulunan pencere başlığına göre taşınır.</summary>
    public static class Layout
    {
        public static readonly Point InventoryTitle = new Point(1665, 94);
        public static readonly Point WarehouseTitle = new Point(1650, 32);
        public static readonly Point Chest = new Point(1575, 337);
        public static readonly Point CloseInventory = new Point(1885, 101);
        public static readonly Point CloseWarehouse = new Point(1896, 35);

        public static Point[] InventorySlots { get { return Grid(1576, 441, 49.1, 49.2, 7, 4); } }
        public static Point[] WarehouseInventorySlots { get { return Grid(1560, 380, 50, 50.2, 7, 4); } }
        public static Point[] MagicBags { get { return new[] { new Point(1373, 328), new Point(1431, 328), new Point(1490, 328) }; } }
        public static Point[] MagicBagTabs { get { return new[] { new Point(1377, 377), new Point(1430, 379), new Point(1483, 379) }; } }
        public static Point[] MagicBagSlots { get { return Grid(1380, 421, 48.5, 50.7, 3, 4); } }

        /// <summary>Kayıttaki p noktasının, başlığı match konumunda bulunan penceredeki karşılığı.</summary>
        public static Point Map(Point p, Point recordedTitle, Match match)
        {
            return new Point(
                match.At.X + (int)Math.Round((p.X - recordedTitle.X) * match.Scale),
                match.At.Y + (int)Math.Round((p.Y - recordedTitle.Y) * match.Scale));
        }

        static Point[] Grid(double x, double y, double dx, double dy, int columns, int rows)
        {
            return Enumerable.Range(0, columns * rows)
                .Select(i => new Point((int)Math.Round(x + dx * (i % columns)), (int)Math.Round(y + dy * (i / columns))))
                .ToArray();
        }
    }

    /// <summary>Seçili eşyaları önce VIP çantaya, sığmayanları Magic Bag'lere taşır. Genie'ye dokunmaz.</summary>
    public class StoreTask
    {
        readonly Game game;
        readonly Keys inventoryKey;
        readonly bool dryRun;
        readonly List<Bitmap> wanted;
        readonly Action<string> log;

        public StoreTask(Game game, Profile profile, Action<string> log)
        {
            this.game = game;
            this.log = log;
            dryRun = profile.DryRun;
            inventoryKey = (Keys)Enum.Parse(typeof(Keys), profile.InventoryKey, true);
            wanted = profile.Items.Where(i => i.Store).Select(i => Vision.FromBase64(i.Icon)).ToList();
        }

        Match inventory, warehouse; // açık pencerelerin ekranda bulunduğu yer

        public void Run()
        {
            if (wanted.Count == 0) { log("Depola seçili eşya yok."); return; }

            OpenInventory();
            if (CountWanted() == 0)
            {
                log("Çantada depolanacak seçili eşya yok.");
                CloseInventory();
                return;
            }

            ToWarehouse();

            OpenInventory();
            ToMagicBags();
            CloseInventory();
        }

        /// <summary>Inventory'deki dolu yuvaların simgeleri. Pencere kapalıysa açar ve sonra kapatır.</summary>
        public List<Bitmap> Scan()
        {
            bool wasOpen = Find("inventory") != null;
            OpenInventory();
            game.Park();
            game.Wait(300);
            var icons = new List<Bitmap>();
            using (var frame = game.Capture())
                foreach (var slot in Layout.InventorySlots)
                {
                    var icon = Vision.Icon(frame, Inv(slot), inventory.Scale);
                    if (Vision.IsEmpty(icon) || icons.Any(x => Vision.SameItem(x, icon))) icon.Dispose();
                    else icons.Add(icon);
                }
            if (!wasOpen) CloseInventory();
            return icons;
        }

        Point Inv(Point recorded) { return Layout.Map(recorded, Layout.InventoryTitle, inventory); }
        Point Ware(Point recorded) { return Layout.Map(recorded, Layout.WarehouseTitle, warehouse); }

        void ToWarehouse()
        {
            game.Click(Inv(Layout.Chest));
            warehouse = WaitFor("warehouse", true).Value;
            foreach (var recorded in Layout.WarehouseInventorySlots)
            {
                Point slot = Ware(recorded);
                using (var icon = Read(slot, warehouse.Scale))
                {
                    if (!IsWanted(icon)) continue;
                    if (dryRun) { log("DENEME: VIP'e sağ tıklanacaktı " + slot); continue; }
                    game.RightClick(slot);
                    if (!Left(slot, warehouse.Scale)) { log("VIP çanta almadı (dolu veya kilitli)."); break; }
                    log("VIP'e aktarıldı.");
                }
            }
            game.Click(Ware(Layout.CloseWarehouse));
            WaitFor("warehouse", false);
        }

        void ToMagicBags()
        {
            for (int bag = 0; bag < 3; bag++)
            {
                if (CountWanted() == 0) return;
                using (var icon = Read(Inv(Layout.MagicBags[bag]), inventory.Scale))
                    if (!Vision.IsColorful(icon)) continue;

                game.Click(Inv(Layout.MagicBagTabs[bag]));
                var free = new Queue<Point>(Layout.MagicBagSlots.Select(Inv)
                    .Where(s => { using (var i = Read(s, inventory.Scale)) return Vision.IsEmpty(i); }).ToList());
                foreach (var recorded in Layout.InventorySlots)
                {
                    if (free.Count == 0) break;
                    Point slot = Inv(recorded);
                    using (var icon = Read(slot, inventory.Scale))
                    {
                        if (!IsWanted(icon)) continue;
                        Point target = free.Dequeue();
                        if (dryRun) { log("DENEME: Bag" + (bag + 1) + " içine sürüklenecekti " + slot + " -> " + target); continue; }
                        game.Drag(slot, target);
                        if (!Left(slot, inventory.Scale))
                        {
                            log("Bag" + (bag + 1) + " eşyayı almadı.");
                            break;
                        }
                        log("Bag" + (bag + 1) + " içine taşındı.");
                    }
                }
                if (dryRun) return;
            }
            if (CountWanted() > 0) log("Boş yer kalmadı; bazı seçili eşyalar çantada duruyor.");
        }

        bool IsWanted(Bitmap icon)
        {
            return !Vision.IsEmpty(icon) && wanted.Any(w => Vision.SameItem(w, icon));
        }

        /// <summary>Açık inventory'de depolanacak eşya sayısı.</summary>
        int CountWanted()
        {
            game.Park();
            game.Wait(250);
            using (var frame = game.Capture())
                return Layout.InventorySlots.Count(s => { using (var i = Vision.Icon(frame, Inv(s), inventory.Scale)) return IsWanted(i); });
        }

        Bitmap Read(Point slot, double scale)
        {
            game.Park();
            game.Wait(200);
            using (var frame = game.Capture()) return Vision.Icon(frame, slot, scale);
        }

        /// <summary>Taşıma sonrası kaynak yuva boşaldı mı.</summary>
        bool Left(Point slot, double scale)
        {
            game.Wait(250);
            using (var after = Read(slot, scale)) return Vision.IsEmpty(after);
        }

        readonly Dictionary<string, Point> lastSeen = new Dictionary<string, Point>();

        Match? Find(string window, bool searchEverywhere = true)
        {
            using (var frame = game.Capture())
            {
                var scales = Finder.Scales(frame.Size);
                Point at;
                Match? match = lastSeen.TryGetValue(window, out at) ? Finder.Window(frame, window, scales, at) : null;
                if (match == null && (searchEverywhere || !lastSeen.ContainsKey(window))) match = Finder.Window(frame, window, scales);
                if (match != null)
                {
                    lastSeen[window] = match.Value.At;
                    if (window == "inventory") inventory = match.Value;
                }
                return match;
            }
        }

        void OpenInventory()
        {
            if (Find("inventory") != null) return;
            game.Press(inventoryKey);
            WaitFor("inventory", true);
        }

        void CloseInventory()
        {
            if (Find("inventory") == null) return;
            game.Click(Inv(Layout.CloseInventory));
            WaitFor("inventory", false);
        }

        Match? WaitFor(string window, bool visible)
        {
            game.Park();
            for (int i = 0; i < 20; i++)
            {
                game.Wait(100);
                var match = Find(window, visible);
                if ((match != null) == visible) return match;
            }
            throw new InvalidOperationException("Beklenen ekran görülmedi: " + window + (visible ? " açılmadı." : " kapanmadı."));
        }
    }
}
