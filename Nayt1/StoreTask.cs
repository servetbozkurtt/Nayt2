using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;


namespace Nayt1
{
    /// <summary>1920x1080 kayıttaki noktalar. Ekranda bulunan pencere başlığına göre taşınır.</summary>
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

    /// <summary>
    /// Task that manages storing items from inventory to warehouse and magic bags.
    /// </summary>
    public class StoreTask : TaskBase
    {
        readonly Keys inventoryKey;
        readonly bool dryRun;
        readonly List<Bitmap> wanted;

        // Cache for window locations
        Match inventory;
        Match warehouse;

        /// <summary>
        /// Creates a new StoreTask.
        /// </summary>
        /// <param name="game">The game window.</param>
        /// <param name="profile">The user profile.</param>
        /// <param name="log">Logging action.</param>
        public StoreTask(Game game, Profile profile, Action<string> log)
            : base(game, profile, log)
        {
            var id = $"StoreTask_{Guid.NewGuid():N}";
            Id = id;
            Name = "Store Task";
            Priority = TaskPriority.Normal;

            dryRun = profile.DryRun;
            inventoryKey = (Keys)Enum.Parse(typeof(Keys), profile.InventoryKey, true);
            wanted = profile.Items.Where(i => i.Store).Select(i => Vision.FromBase64(i.Icon)).ToList();
        }

        /// <summary>
        /// Runs the store task asynchronously.
        /// </summary>
        /// <param name="cancellationToken">Token to monitor for cancellation.</param>
        /// <returns>A task result.</returns>
        protected override async Task<TaskResult> RunAsync(CancellationToken cancellationToken)
        {
            if (wanted.Count == 0)
            {
                return new TaskResult(TaskState.Completed, "Depola seçili eşya yok.");
            }

            try
            {
                log("Store task started.");
                
                // Check cancellation
                cancellationToken.ThrowIfCancellationRequested();

                OpenInventory();
                if (CountWanted() == 0)
                {
                    log("Çantada depolanacak seçili eşya yok.");
                    CloseInventory();
                    return new TaskResult(TaskState.Completed, "Çantada depolanacak eşya yok.");
                }

                ToWarehouse();

                OpenInventory();
                await ToMagicBagsAsync(cancellationToken);
                CloseInventory();

                log("Store task completed.");
                return new TaskResult(TaskState.Completed, "Eşyalar başarıyla kaydedildi.");
            }
            catch (OperationCanceledException)
            {
                log("Store task cancelled.");
                return new TaskResult(TaskState.Cancelled, "Store task iptal edildi.");
            }
            catch (Exception ex)
            {
                log($"Store task error: {ex.Message}");
                return new TaskResult(TaskState.Failed, $"Store task hatası: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Opens the inventory window.
        /// </summary>
        public void OpenInventory()
        {
            if (Find("inventory") != null) return;
            game.Press(inventoryKey);
            WaitFor("inventory", true);
        }

        /// <summary>
        /// Closes the inventory window.
        /// </summary>
        public void CloseInventory()
        {
            if (Find("inventory") == null) return;
            game.Click(Inv(Layout.CloseInventory));
            WaitFor("inventory", false);
        }

        /// <summary>
        /// Scans the inventory for icons.
        /// </summary>
        /// <returns>List of found bitmaps.</returns>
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

        /// <summary>
        /// Transfers items to the warehouse.
        /// </summary>
        public void ToWarehouse()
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

        /// <summary>
        /// Transfers items to magic bags.
        /// </summary>
        public async Task ToMagicBagsAsync(CancellationToken cancellationToken)
        {
            for (int bag = 0; bag < 3; bag++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (CountWanted() == 0) return;
                using (var icon = Read(Inv(Layout.MagicBags[bag]), inventory.Scale))
                    if (!Vision.IsColorful(icon)) continue;

                game.Click(Inv(Layout.MagicBagTabs[bag]));
                var free = new Queue<Point>(Layout.MagicBagSlots.Select(Inv)
                    .Where(s => { using (var i = Read(s, inventory.Scale)) return Vision.IsEmpty(i); }).ToList());
                foreach (var recorded in Layout.InventorySlots)
                {
                    cancellationToken.ThrowIfCancellationRequested();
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

        /// <summary>
        /// Counts wanted items in inventory.
        /// </summary>
        /// <returns>Count of wanted items.</returns>
        public int CountWanted()
        {
            game.Park();
            game.Wait(250);
            using (var frame = game.Capture())
                return Layout.InventorySlots.Count(s => { using (var i = Vision.Icon(frame, Inv(s), inventory.Scale)) return IsWanted(i); });
        }

        /// <summary>
        /// Reads an icon from a slot.
        /// </summary>
        /// <param name="slot">The slot point.</param>
        /// <param name="scale">Scale factor.</param>
        /// <returns>The bitmap.</returns>
        public Bitmap Read(Point slot, double scale)
        {
            game.Park();
            game.Wait(200);
            using (var frame = game.Capture()) return Vision.Icon(frame, slot, scale);
        }

        /// <summary>
        /// Checks if an item is empty after transfer.
        /// </summary>
        /// <param name="slot">The slot point.</param>
        /// <param name="scale">Scale factor.</param>
        /// <returns>True if the slot is empty.</returns>
        public bool Left(Point slot, double scale)
        {
            game.Wait(250);
            using (var after = Read(slot, scale)) return Vision.IsEmpty(after);
        }

        /// <summary>
        /// Finds a window by name.
        /// </summary>
        /// <param name="window">The window name to find.</param>
        /// <param name="searchEverywhere">Whether to search everywhere.</param>
        /// <returns>The match, or null.</returns>
        Match? Find(string window, bool searchEverywhere = true)
        {
            using (var frame = game.Capture())
            {
                var scales = Finder.Scales(frame.Size);
                Point at;
                Match? match = null;
                if (lastSeen.TryGetValue(window, out at))
                    match = Finder.Window(frame, window, scales, at);
                if (match == null && (searchEverywhere || !lastSeen.ContainsKey(window)))
                    match = Finder.Window(frame, window, scales);
                if (match != null)
                {
                    lastSeen[window] = match.Value.At;
                    if (window == "inventory") inventory = match.Value;
                }
                return match;
            }
        }

        /// <summary>
        /// Waits for a window to appear or disappear.
        /// </summary>
        /// <param name="window">The window name to wait for.</param>
        /// <param name="visible">Whether to wait for the window to be visible.</param>
        /// <returns>The match when condition is met.</returns>
        /// <exception cref="InvalidOperationException">When the window state doesn't change as expected.</exception>
        public Match? WaitFor(string window, bool visible)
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

        // Shared last-seen cache
        readonly Dictionary<string, Point> lastSeen = new Dictionary<string, Point>();
    }
}