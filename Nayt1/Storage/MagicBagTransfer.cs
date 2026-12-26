using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;

namespace Nayt1
{
    /// <summary>Seçili eşyaları çantadan takılı Magic Bag'lere taşır.</summary>
    public class MagicBagTransfer
    {
        readonly Game game;
        readonly StorageScreen screen;
        readonly ItemRules rules;
        readonly bool dryRun;
        readonly Action<string> log;

        public MagicBagTransfer(Game game, StorageScreen screen, ItemRules rules, bool dryRun, Action<string> log)
        {
            this.game = game; this.screen = screen; this.rules = rules; this.dryRun = dryRun; this.log = log;
        }

        /// <summary>
        /// Transfers items to magic bags.
        /// </summary>
        public void Run(CancellationToken cancellationToken)
        {
            while (true)
                try { BagPass(cancellationToken); return; }
                catch (Game.PlanChangedException) { log("Magic Bag aktarımına ekrana yeniden bakılarak devam ediliyor."); screen.OpenInventory(); }
        }

        void BagPass(CancellationToken cancellationToken)
        {
            if (screen.CountSlots(rules.ForBag) == 0 || !screen.OpenBagPanel()) return;
            int plan = game.Pauses; // bundan sonra beklenirse envanter/panel kapanmış, sekme değişmiş olabilir: her okumadan sonra bakılır
            Action check = () => { if (plan != game.Pauses) throw new Game.PlanChangedException(); };
            for (int bag = 0; bag < 3; bag++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (screen.CountSlots(rules.ForBag) == 0) return;
                check();
                // Yuvaları tek tek (park + bekleme + yakalama) okumak yavaştı: bag takılı mı bakılır, sekmeye geçilir, tek kareden
                // hem boş yuvalar hem taşınacak eşyalar okunur. Taşıma yalnızca kendi yuvasını değiştirir; kalan yuvalar aynı kareden geçerlidir.
                using (var look = screen.Snapshot(120))
                using (var icon = Vision.Icon(look, screen.Inv(Layout.MagicBags[bag]), screen.Inventory.Scale))
                    if (!Vision.IsColorful(icon)) { check(); DevLog.Write("Depo", "Bag" + (bag + 1) + " takılı değil, atlandı."); continue; }

                game.WithPlan(plan, () => game.Click(screen.Inv(Layout.MagicBagTabs[bag])));
                Queue<Point> free;
                var sources = new List<Point>();
                using (var frame = screen.Snapshot(150))
                {
                    free = new Queue<Point>(Layout.MagicBagSlots.Select(screen.Inv)
                        .Where(s => { using (var i = Vision.Icon(frame, s, screen.Inventory.Scale)) return Vision.IsEmpty(i); }).ToList());
                    foreach (var recorded in Layout.InventorySlots)
                    {
                        Point slot = screen.Inv(recorded);
                        using (var icon = Vision.Icon(frame, slot, screen.Inventory.Scale))
                            if (rules.ForBag(icon)) sources.Add(slot);
                    }
                }
                DevLog.Write("Depo", "Bag" + (bag + 1) + " boş yuva sayısı: " + free.Count + ", taşınacak eşya: " + sources.Count);
                check();
                if (free.Count == 0) { log("Bag" + (bag + 1) + " dolu; eşya alınamadı."); continue; }
                int refused = 0;
                foreach (var slot in sources)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (free.Count == 0) { log("Bag" + (bag + 1) + " doldu."); break; }
                    Point target = free.Dequeue();
                    if (dryRun) { log("DENEME: Bag" + (bag + 1) + " içine sürüklenecekti " + slot + " -> " + target); continue; }
                    game.WithPlan(plan, () => game.Drag(slot, target));
                    bool moved = Arrived(slot);
                    if (!moved) { game.WithPlan(plan, () => game.Drag(slot, target)); moved = Arrived(slot); } // sürükleme yutulmuş olabilir
                    if (!moved)
                    {
                        // Tek eşya taşınamıyorsa kalanları bırakma; üst üste iki eşya gitmiyorsa sorun bag'dedir.
                        log("Bag" + (bag + 1) + " eşyayı almadı: " + slot);
                        if (++refused >= 2) break;
                        continue;
                    }
                    refused = 0;
                    log("Bag" + (bag + 1) + " içine taşındı.");
                }
                if (dryRun) return;
            }
            int left = screen.CountSlots(rules.ForBag);
            if (left > 0) log(left + " seçili eşya çantada kaldı: Magic Bag takılı değil ya da yeri yok.");
        }

        /// <summary>Eşya yuvadan çıktı mı? Magic Bag'e yığın kutusuz, bütün olarak gider. Bakılırken skill/pot tuşları bekletilir.</summary>
        bool Arrived(Point slot)
        {
            SkillBar.Hold = true;
            try { return screen.Left(slot, screen.Inventory.Scale, 120) || screen.Left(slot, screen.Inventory.Scale, 300); }
            finally { SkillBar.Hold = false; }
        }
    }
}
