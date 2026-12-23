using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;


namespace Nayt1
{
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

            // Çözünüm bağımsızlığı: mevcut oyun penceresi boyutuna göre ölçekleme
            var clientSize = game.Client().Size;
            ResolutionContext.Update(clientSize);

            dryRun = profile.DryRun;
            // InventoryKey VIP key'li oyunlarda kullanılır; opsiyonel olduğu için boşsa Varsayılan 'I' tuşu
            inventoryKey = string.IsNullOrWhiteSpace(profile.InventoryKey) ? Keys.I : (Keys)Enum.Parse(typeof(Keys), profile.InventoryKey, true);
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
            // Eğer envanter zaten kapalıysa aç
            bool wasOpen = Find("inventory") != null;
            if (!wasOpen) OpenInventory();

            // Inventory tamamen açılana kadar bekle (animasyon süresi)
            // Envanter başlığı görünene kadar en fazla 3 saniye dene
            for (int i = 0; i < 30; i++)
            {
                game.Wait(100);
                if (Find("inventory") != null) break;
            }

            game.Park();

            // Tek bir ekran görüntüsü alıp tüm slotları ondan oku (performans)
            using (var frame = game.Capture())
            {
                // Inventory match'i yoksa (ilk kez açılıyorsa) şimdi bulmaya çalış
                if (inventory.At == default(Point))
                {
                    var match = Find("inventory");
                    if (match == null)
                    {
                        if (!wasOpen) CloseInventory();
                        throw new InvalidOperationException("Envanter penceresi bulunamadı. Ekranda envanter görünmüyor.");
                    }
                    inventory = match.Value;
                }

                var icons = new List<Bitmap>();
                foreach (var slot in Layout.InventorySlots)
                {
                    var icon = Vision.Icon(frame, Inv(slot), inventory.Scale);
                    if (Vision.IsEmpty(icon) || icons.Any(x => Vision.SameItem(x, icon)))
                        icon.Dispose();
                    else
                        icons.Add(icon);
                }

                if (!wasOpen) CloseInventory();
                return icons;
            }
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