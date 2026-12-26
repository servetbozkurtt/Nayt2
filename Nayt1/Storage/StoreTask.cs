using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Nayt1
{
    /// <summary>
    /// Çantayı boşaltma görevi: parçaları sırayla çalıştırır (çöp, VIP, Magic Bag, doluluk). Ekran işi StorageScreen'de, eşya seçimi ItemRules'ta.
    /// </summary>
    public class StoreTask : TaskBase
    {
        readonly bool dryRun;
        /// <summary>Yalnızca ağırlık kontrolü + çöpe atma (VIP/Magic Bag aktarımı yok). Envanter kapalıysa açılır, işi bitince kapatılır.</summary>
        public bool WeightOnly;
        /// <summary>"Çöpe at" eşyalarının hepsi ağırlığa bakılmadan atılır ("Şimdi aktar" ve çanta dolunca). Kapalıysa yalnızca ağırlık eşiğinde.</summary>
        public bool TrashAll;
        /// <summary>İş bitince çanta, Magic Bag'ler ve VIP deposunun hepsi dolu mu diye bak; sonuç AllFull.</summary>
        public bool CheckFull;
        /// <summary>Hiçbir eşyaya dokunma, yalnızca doluluğa bak (CheckFull ile).</summary>
        public bool CheckOnly;
        public bool AllFull { get { return fullness.AllFull; } }
        /// <summary>Yapacak iş var mı (taşınacak ya da atılacak eşya seçili).</summary>
        public bool HasWork { get { return rules.HasTransfers || rules.HasTrash; } }

        readonly ItemRules rules;
        readonly StorageScreen screen;
        readonly TrashDisposer trash;
        readonly WarehouseTransfer warehouse;
        readonly MagicBagTransfer magicBags;
        readonly FullnessCheck fullness;

        /// <summary>
        /// Creates a new StoreTask.
        /// </summary>
        /// <param name="game">The game window.</param>
        /// <param name="profile">The user profile.</param>
        /// <param name="log">Logging action.</param>
        public StoreTask(Game game, Profile profile, Action<string> log)
            : base(game, log)
        {
            Name = "Store Task";

            // Çözünüm bağımsızlığı: mevcut oyun penceresi boyutuna göre ölçekleme
            var clientSize = game.Client().Size;
            ResolutionContext.Update(clientSize);
            DevLog.Write("Depo", "StoreTask oluşturuldu: istemci=" + game.Client() + " ölçekX=" + ResolutionContext.ScaleX.ToString("0.###") + " ölçekY=" + ResolutionContext.ScaleY.ToString("0.###")
                + " UiScale(profil)=" + profile.UiScale + " envanterTuşu=" + profile.InventoryKey + " deneme=" + profile.DryRun + " depolanacakEşya=" + profile.Items.Count(i => i.Store));

            Finder.UiScale = profile.UiScale;
            dryRun = profile.DryRun;
            // InventoryKey VIP key'li oyunlarda kullanılır; opsiyonel olduğu için boşsa Varsayılan 'I' tuşu
            var inventoryKey = profile.InventoryKeyOrDefault();
            screen = new StorageScreen(game, inventoryKey, windows, this.log);
            rules = new ItemRules(profile);
            trash = new TrashDisposer(game, screen, rules, dryRun, profile.TrashFreeWeight > 0 ? profile.TrashFreeWeight : 25.0, this.log);
            warehouse = new WarehouseTransfer(game, screen, rules, dryRun, this.log);
            magicBags = new MagicBagTransfer(game, screen, rules, dryRun, this.log);
            fullness = new FullnessCheck(game, screen, this.log);
        }

        /// <summary>
        /// Runs the store task asynchronously.
        /// </summary>
        /// <param name="cancellationToken">Token to monitor for cancellation.</param>
        /// <returns>A task result.</returns>
        protected override Task<TaskResult> RunAsync(CancellationToken cancellationToken)
        {
            if (!CheckFull && (!HasWork || (WeightOnly && !rules.HasTrash)))
            {
                return Task.FromResult(new TaskResult(TaskState.Completed, "Taşınacak ya da çöpe atılacak eşya seçilmemiş."));
            }

            game.PauseLog = log;
            try
            {
                log("Store task started.");
                if (dryRun)
                    log("DENEME MODU AÇIK: hiçbir eşya taşınmayacak, sadece ne yapılacağı yazılacak. Gerçekten taşımak için 'Deneme modu' kutusunun işaretini kaldırın.");
                
                // Check cancellation
                cancellationToken.ThrowIfCancellationRequested();

                bool wasOpen = WeightOnly && screen.Find("inventory") != null;
                screen.OpenInventory();
                // Ağırlık kontrolü VIP/Magic Bag aktarımından bağımsızdır: key olmasa da, taşınacak eşya olmasa da çalışır.
                if (!CheckOnly) trash.Run(TrashAll);
                if (WeightOnly || CheckOnly)
                {
                    CheckFullness();
                    if (!wasOpen) screen.CloseInventory();
                    return Task.FromResult(new TaskResult(TaskState.Completed, "Ağırlık kontrolü bitti."));
                }
                if (!rules.HasTransfers)
                {
                    CheckFullness();
                    screen.CloseInventory();
                    return Task.FromResult(new TaskResult(TaskState.Completed, "Ağırlık kontrolü bitti."));
                }
                if (screen.CountSlots(rules.IsWanted) == 0)
                {
                    log("Çantada depolanacak seçili eşya yok.");
                    CheckFullness();
                    screen.CloseInventory();
                    return Task.FromResult(new TaskResult(TaskState.Completed, "Çantada depolanacak eşya yok."));
                }

                int warehouseable = screen.CountSlots(i => rules.IsWanted(i) && !rules.BagOnly(i));
                if (warehouseable > 0) warehouse.Run();
                else DevLog.Write("Depo", "Warehouse'a girebilecek eşya yok (hepsi 'yalnızca Magic Bag'): warehouse atlanıyor.");

                screen.OpenInventory();
                magicBags.Run(cancellationToken);
                CheckFullness();
                screen.CloseInventory();

                log("Store task completed.");
                return Task.FromResult(new TaskResult(TaskState.Completed, "Eşyalar başarıyla kaydedildi."));
            }
            catch (OperationCanceledException)
            {
                log("Store task cancelled.");
                return Task.FromResult(new TaskResult(TaskState.Cancelled, "Store task iptal edildi."));
            }
            catch (Exception ex)
            {
                DevLog.Error("Depo", ex);
                log($"Store task error: {ex.Message}");
                return Task.FromResult(new TaskResult(TaskState.Failed, $"Store task hatası: {ex.Message}", ex));
            }
        }

        void CheckFullness() { if (CheckFull) fullness.Run(); }

        /// <summary>Çantadaki eşyaları listeler.</summary>
        public List<ScannedItem> Scan() { return new InventoryScanner(game, screen, log).Scan(); }
    }
}
