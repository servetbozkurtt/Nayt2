using System;
using System.Drawing;
using System.Linq;

namespace Nayt1
{
    /// <summary>Seçili eşyaları çantadan VIP deposuna taşır.</summary>
    public class WarehouseTransfer
    {
        readonly Game game;
        readonly StorageScreen screen;
        readonly ItemRules rules;
        readonly bool dryRun;
        readonly Action<string> log;
        QuantityBox box;

        public WarehouseTransfer(Game game, StorageScreen screen, ItemRules rules, bool dryRun, Action<string> log)
        {
            this.game = game; this.screen = screen; this.rules = rules; this.dryRun = dryRun; this.log = log;
        }

        /// <summary>
        /// Transfers items to the warehouse.
        /// </summary>
        public void Run()
        {
            for (bool again = false; ; again = true)
                try { WarehousePass(again); return; }
                catch (Game.PlanChangedException) { log("VIP aktarımına ekrana yeniden bakılarak devam ediliyor."); }
        }

        /// <summary>
        /// Oyun arkada kaldıysa VIP penceresi kapanmış olabilir ve kapalıyken sağ tık eşyayı kullanır/giydirir: her sağ tık, kare
        /// alındığından beri beklenmediyse yapılır; yoksa PlanChangedException ile baştan (pencere kontrolü ve yeni kare) geçilir.
        /// </summary>
        void WarehousePass(bool again)
        {
            int plan = game.Pauses;
            Match? open = again ? screen.Find("warehouse") : null;
            if (again && open == null) screen.OpenInventory();
            try
            {
                if (open == null) game.Click(screen.Inv(Layout.Chest));
                screen.Warehouse = open ?? screen.WaitFor("warehouse", true, 20).Value;
            }
            catch (InvalidOperationException)
            {
                if (plan != game.Pauses) throw new Game.PlanChangedException();
                // VIP key yok/süresi bitmiş: pencere hiç açılmaz. Görevi bozma, eşyalar Magic Bag'e gitsin.
                log("VIP warehouse açılmadı (VIP key yok olabilir): Magic Bag'e geçiliyor.");
                return;
            }
            box = new QuantityBox(game, screen.Warehouse);
            // Yuvaları tek tek (park + 200 ms bekleme + tam kare) okumak ~5 sn sürüyordu. İmleç bir kez park edilip tek kare alınır;
            // yuvalar aynı kareden okunur (aktarım yapılan yuva dışındakiler değişmez, sıradaki yuvalar etkilenmez).
            Bitmap snapshot = screen.Snapshot(120, out plan);
            if (screen.Find("warehouse") == null) { snapshot.Dispose(); throw new Game.PlanChangedException(); }
            int room = StorageScreen.CountEmpty(snapshot, Layout.WarehouseSlots.Select(screen.Ware), screen.Warehouse.Scale), refused = 0;
            DevLog.Write("Depo", "VIP deposunda boş yuva: " + room);
            var stay = rules.KeepCounts(); // aynı eşyanın yığınları arasında paylaşılır
            foreach (var recorded in Layout.WarehouseInventorySlots)
            {
                Point slot = screen.Ware(recorded);
                using (var icon = Vision.Icon(snapshot, slot, screen.Warehouse.Scale))
                {
                    if (!rules.IsWanted(icon)) continue;
                    if (rules.BagOnly(icon)) { DevLog.Write("Depo", "Yalnızca Magic Bag eşyası warehouse'a gönderilmiyor: " + slot); continue; }
                    if (dryRun) { log("DENEME: VIP'e sağ tıklanacaktı " + slot + (rules.KeepOf(icon) > 0 ? " (üstte " + rules.KeepOf(icon) + " adet kalacak)" : "")); continue; }
                    int which = rules.WantedIndex(icon);
                    if (which >= 0 && stay[which] > 0) { if (MovePart(snapshot, slot, ref stay[which], plan)) room--; continue; }
                    game.WithPlan(plan, () => game.RightClick(slot));
                    if (!Quantity(slot, screen.Warehouse.Scale))
                    {
                        // Depo doluysa ötekiler de girmez: bırak. Yer varsa bu eşya depolanamıyordur: sıradakine geç (o Magic Bag'e gider).
                        if (room <= 0) { log("VIP deposu dolu."); break; }
                        if (++refused >= 6) { log("VIP üst üste " + refused + " eşyayı almadı: bırakıldı."); break; }
                        DevLog.Write("Depo", "VIP eşyayı almadı (depolanamaz olabilir): " + slot);
                        continue;
                    }
                    refused = 0; room--;
                    log("VIP'e aktarıldı.");
                }
            }
            snapshot.Dispose();
            screen.ClickToClose("warehouse", () => screen.Ware(Layout.CloseWarehouse));
        }

        /// <summary>
        /// Yığının, üstte kalacak adetten fazlasını VIP'e koyar. stay: bu eşyadan daha kaç adet üstte kalmalı (kalan düşülür).
        /// Sayı okunamaz ya da yazılamazsa yığına dokunulmaz. VIP'e bir şey konduysa true.
        /// </summary>
        bool MovePart(Bitmap snapshot, Point slot, ref int stay, int plan)
        {
            if (QuantityBox.ShowsOne(snapshot, slot, screen.Warehouse.Scale)) { stay--; DevLog.Write("Depo", "Tek adet, üstte kalıyor: " + slot); return false; }
            SkillBar.Hold = true; // skill/pot rakamları kutuya yazılmasın
            try
            {
                game.WithPlan(plan, () => game.RightClick(slot));
                game.Wait(120); // imleç hemen çekilirse oyun tıklamayı yutuyor
                game.Park();
                bool opened = box.WaitOpen();
                if (plan != game.Pauses) { if (opened) box.Cancel(); throw new Game.PlanChangedException(); } // kutu yarım okunabilir: baştan
                if (!opened) { DevLog.Write("Depo", "Miktar kutusu açılmadı " + slot + ": yığın değil ya da depolanamıyor."); return screen.Left(slot, screen.Warehouse.Scale, 100); }
                int? count = box.Read();
                if (plan != game.Pauses) { box.Cancel(); throw new Game.PlanChangedException(); }
                if (count == null) { box.Cancel(); stay = 0; log("Yığındaki adet okunamadı, dokunulmadı: " + slot); return false; }
                int remains = Math.Min(count.Value, stay), amount = count.Value - remains;
                stay -= remains;
                if (amount == 0) { box.Cancel(); DevLog.Write("Depo", "Yığın " + count + " adet, hepsi üstte kalıyor: " + slot); return false; }
                if (remains > 0 && !box.Type(amount)) { box.Cancel(); log("Adet yazılamadı, yığına dokunulmadı: " + slot); return false; }
                if (plan != game.Pauses) { box.Cancel(); throw new Game.PlanChangedException(); }
                if (!box.Confirm()) { log("Miktar onaylanamadı: " + slot); return false; }
                log("VIP'e " + amount + " adet aktarıldı, üstte " + remains + " kaldı.");
                return true;
            }
            finally { SkillBar.Hold = false; }
        }

        /// <summary>ConfirmQuantity süresince skill/pot tuşları bekletilir: rakam tuşu açık miktar kutusuna yazılıp adedi değiştirirdi.</summary>
        bool Quantity(Point slot, double scale)
        {
            SkillBar.Hold = true;
            try { return ConfirmQuantity(slot, scale); }
            finally { SkillBar.Hold = false; }
        }

        /// <summary>
        /// Taşıma sonrası: eşya yuvadan çıktıysa tamam. VIP'te yığınlar için "Please enter the quantity" kutusu açılır (varsayılan: hepsi);
        /// kutu görülünce Confirm'e fareyle basılır. Klavye kullanılmaz: kutu yokken Enter sohbeti açar, sonraki tuşlar oraya yazılırdı.
        /// </summary>
        bool ConfirmQuantity(Point slot, double scale)
        {
            if (screen.Left(slot, scale, 120)) return true;

            if (!box.WaitOpen())
            {
                bool gone = screen.Left(slot, scale, 50); // kutusuz ama geç gitmiş olabilir
                if (!gone) DevLog.Write("Depo", "Eşya hâlâ yuvada " + slot + ", miktar kutusu da açılmadı: oyun taşımadı (yer yok/depolanamaz).");
                return gone;
            }
            bool left = box.Confirm() && screen.Left(slot, scale, 150);
            DevLog.Write("Depo", "Miktar kutusu onaylandı " + slot + ": " + (left ? "eşya gitti." : "eşya gitmedi."));
            return left;
        }
    }
}
