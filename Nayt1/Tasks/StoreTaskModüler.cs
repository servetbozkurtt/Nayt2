namespace Nayt1.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Drawing;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Nayt1;

    public class StoreTaskModuler : TaskBase
    {
        private readonly List<Bitmap> wantedIcons;
        private Point? inventoryPosition;
        private Point? warehousePosition;

        public StoreTaskModuler(Game game, Profile profile, Action<string> logger)
            : base(game, profile, logger)
        {
            description = "Mağaza Transfer Görevi";
            priority = TaskPriority.High;
            wantedIcons = profile.Items?
                .Where(i => i.Store)
                .Select(i => Vision.FromBase64(i.Icon))
                .ToList() ?? new List<Bitmap>();
        }

        public override async Task RunAsync()
        {
            if (wantedIcons.Count == 0)
            {
                logger("Depola seçili eşya yok.");
                State = TaskState.Completed;
                Result = TaskResult.Success;
                return;
            }

            try
            {
                await Task.Run(() =>
                {
                    OpenInventory();
                    if (CountWanted() == 0)
                    {
                        logger("Çantada depolanacak seçili eşya yok.");
                        CloseInventory();
                        State = TaskState.Completed;
                        Result = TaskResult.Success;
                        return;
                    }

                    ToWarehouse();

                    OpenInventory();
                    ToMagicBags();
                    CloseInventory();

                    State = TaskState.Completed;
                    Result = TaskResult.Success;
                }, cts.Token);
            }
            catch (OperationCanceledException)
            {
                State = TaskState.Cancelled;
                Result = TaskResult.Cancelled;
            }
            catch (Exception ex)
            {
                State = TaskState.Failed;
                Result = TaskResult.Failed;
                logger($"Mağaza görev hatası: {ex.Message}");
            }
        }

        private void OpenInventory()
        {
            if (FindWindow("inventory") != null) return;
            game.Press(profile.InventoryKey);
            WaitForWindow("inventory", true);
        }

        private void CloseInventory()
        {
            if (FindWindow("inventory") == null) return;
            Click(Inv(Layout.CloseInventory));
            WaitForWindow("inventory", false);
        }

        private void ToWarehouse()
        {
            Click(Inv(Layout.Chest));
            warehouse = WaitForWindow("warehouse", true).Value;

            foreach (var recorded in Layout.WarehouseInventorySlots)
            {
                Point slot = Ware(recorded);
                using (var icon = Read(slot, warehouse.Value.Scale))
                {
                    if (!IsWanted(icon)) continue;
                    if (dryRun) { logger("DENEME: VIP'e sağ tıklanacaktı " + slot); continue; }
                    game.RightClick(slot);
                    if (!Left(slot, warehouse.Value.Scale)) { logger("VIP çanta almadı (dolu veya kilitli)."); break; }
                    logger("VIP'e aktarıldı.");
                }
            }
            Click(Ware(Layout.CloseWarehouse));
            WaitForWindow("warehouse", false);
        }

        private void ToMagicBags()
        {
            for (int bag = 0; bag < 3; bag++)
            {
                if (CountWanted() == 0) return;
                using (var icon = Read(Inv(Layout.MagicBags[bag]), inventory.Value.Scale))
                    if (!Vision.IsColorful(icon)) continue;

                Click(Inv(Layout.MagicBagTabs[bag]));
                var free = new Queue<Point>(Layout.MagicBagSlots.Select(Inv)
                    .Where(s => { using (var i = Read(s, inventory.Value.Scale)) return Vision.IsEmpty(i); }).ToList());

                foreach (var recorded in Layout.InventorySlots)
                {
                    if (free.Count == 0) break;
                    Point slot = Inv(recorded);
                    using (var icon = Read(slot, inventory.Value.Scale))
                    {
                        if (!IsWanted(icon)) continue;
                        Point target = free.Dequeue();
                        if (dryRun) { logger("DENEME: Bag" + (bag + 1) + " içine sürüklenecekti " + slot + " -> " + target); continue; }
                        game.Drag(slot, target);
                        if (!Left(slot, inventory.Value.Scale))
                        {
                            logger("Bag" + (bag + 1) + " eşyayı almadı.");
                            break;
                        }
                        logger("Bag" + (bag + 1) + " içine taşındı.");
                    }
                }
                if (dryRun) return;
            }
            if (CountWanted() > 0) logger("Boş yer kalmadı; bazı seçili eşyalar çantada duruyor.");
        }

        private bool IsWanted(Bitmap icon)
        {
            return !Vision.IsEmpty(icon) && wantedIcons.Any(w => Vision.SameItem(w, icon));
        }

        private int CountWanted()
        {
            game.Park();
            game.Wait(250);
            using (var frame = game.Capture())
                return Layout.InventorySlots.Count(s => { using (var i = Vision.Icon(frame, Inv(s), inventory.Value.Scale)) return IsWanted(i); });
        }

        private Bitmap Read(Point slot, double scale)
        {
            game.Park();
            game.Wait(200);
            using (var frame = game.Capture()) return Vision.Icon(frame, slot, scale);
        }

        private bool Left(Point slot, double scale)
        {
            game.Wait(250);
            using (var after = Read(slot, scale)) return Vision.IsEmpty(after);
        }

        private Match? FindWindow(string window, bool searchEverywhere = true)
        {
            using (var frame = game.Capture())
            {
                var scales = Finder.Scales(frame.Size);
                Point at;
                Match? match = inventoryPosition.TryGetValue(out at) ? Finder.Window(frame, window, scales, at) : null;
                if (match == null && (searchEverywhere || !inventoryPosition.HasValue)) match = Finder.Window(frame, window, scales);
                if (match != null)
                {
                    inventoryPosition = match.Value.At;
                    if (window == "inventory") inventoryPosition = match.Value.At;
                }
                return match;
            }
        }

        private void WaitForWindow(string window, bool visible)
        {
            game.Park();
            for (int i = 0; i < 20; i++)
            {
                game.Wait(100);
                var match = FindWindow(window, visible);
                if ((match != null) == visible) return;
            }
            throw new InvalidOperationException("Beklenen ekran görülmedi: " + window + (visible ? " açılmadı." : " kapanmadı."));
        }

        protected Layout Layout => new Layout();
    }
}