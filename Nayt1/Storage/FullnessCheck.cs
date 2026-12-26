using System;
using System.Linq;

namespace Nayt1
{
    /// <summary>Çanta, Magic Bag'ler ve VIP deposunun hepsi dolu mu (Town şartı).</summary>
    public class FullnessCheck
    {
        readonly Game game;
        readonly StorageScreen screen;
        readonly Action<string> log;
        public bool AllFull { get; private set; }

        public FullnessCheck(Game game, StorageScreen screen, Action<string> log) { this.game = game; this.screen = screen; this.log = log; }

        /// <summary>
        /// AllFull'u belirler: çantada, takılı her Magic Bag'de ve VIP deposunda tek boş yuva kalmadıysa true.
        /// Ucuzdan pahalıya bakılır; biri boşsa ötekiler açılmaz. Takılı olmayan bag ve açılmayan VIP (key yok) "yer yok" sayılır.
        /// </summary>
        public void Run()
        {
            int plan;
            do { plan = game.Pauses; AllFull = false; ReadAllFullOnce(); }
            while (plan != game.Pauses); // araya bekleme girdiyse okunanlara güvenilmez: yanlışlıkla Town atılmasın
        }

        void ReadAllFullOnce()
        {
            screen.OpenInventory();
            int free = screen.CountSlots(Vision.IsEmpty);
            if (free > 0) { log("Town şartı yok: çantada " + free + " boş yuva var."); return; }

            if (!screen.OpenBagPanel()) return; // görülmeyen bag dolu sayılmaz
            for (int bag = 0; bag < Layout.MagicBags.Length; bag++)
            {
                using (var look = screen.Snapshot(120))
                using (var icon = Vision.Icon(look, screen.Inv(Layout.MagicBags[bag]), screen.Inventory.Scale))
                    if (!Vision.IsColorful(icon)) continue;
                game.Click(screen.Inv(Layout.MagicBagTabs[bag]));
                using (var frame = screen.Snapshot(250)) free = StorageScreen.CountEmpty(frame, Layout.MagicBagSlots.Select(screen.Inv), screen.Inventory.Scale);
                if (free > 0) { log("Town şartı yok: Bag" + (bag + 1) + " içinde " + free + " boş yuva var."); return; }
            }

            game.Click(screen.Inv(Layout.Chest));
            try { screen.Warehouse = screen.WaitFor("warehouse", true, 20).Value; }
            catch (InvalidOperationException)
            {
                log("Çanta ve Magic Bag'ler dolu, VIP deposu açılmadı (key yok sayıldı): hepsi dolu.");
                AllFull = true;
                return;
            }
            using (var frame = screen.Snapshot(300)) free = StorageScreen.CountEmpty(frame, Layout.WarehouseSlots.Select(screen.Ware), screen.Warehouse.Scale);
            screen.ClickToClose("warehouse", () => screen.Ware(Layout.CloseWarehouse));
            AllFull = free == 0;
            log(AllFull ? "Çanta, Magic Bag'ler ve VIP deposu tamamen dolu." : "Town şartı yok: VIP deposunda " + free + " boş yuva var.");
        }
    }
}
