using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;


namespace Nayt1
{
    /// <summary>Taramada bulunan farklı bir eşya: simgesi.</summary>
    public class ScannedItem
    {
        public Bitmap Icon;
    }

    /// <summary>
    /// Task that manages storing items from inventory to warehouse and magic bags.
    /// </summary>
    public class StoreTask : TaskBase
    {
        readonly Keys inventoryKey;
        readonly bool dryRun;
        /// <summary>Yalnızca ağırlık kontrolü + çöpe atma (VIP/Magic Bag aktarımı yok). Envanter kapalıysa açılır, işi bitince kapatılır.</summary>
        public bool WeightOnly;
        /// <summary>"Çöpe at" eşyalarının hepsi ağırlığa bakılmadan atılır ("Şimdi aktar" ve çanta dolunca). Kapalıysa yalnızca ağırlık eşiğinde.</summary>
        public bool TrashAll;
        /// <summary>İş bitince çanta, Magic Bag'ler ve VIP deposunun hepsi dolu mu diye bak; sonuç AllFull.</summary>
        public bool CheckFull;
        /// <summary>Hiçbir eşyaya dokunma, yalnızca doluluğa bak (CheckFull ile).</summary>
        public bool CheckOnly;
        public bool AllFull { get; private set; }
        /// <summary>Yapacak iş var mı (taşınacak ya da atılacak eşya seçili).</summary>
        public bool HasWork { get { return wanted.Count > 0 || moveOthers || trash.Count > 0; } }
        readonly List<Bitmap> wanted;
        /// <summary>"Üstümde kalsın" eşyalar. moveOthers açıkken bunlar dışındaki her eşya taşınır.</summary>
        readonly List<Bitmap> kept;
        readonly bool moveOthers;
        /// <summary>"Çöpe at" eşyalar ve tetik eşiği (kapasite - mevcut ağırlık bu değere inince atılır).</summary>
        readonly List<Bitmap> trash;
        readonly double trashFree;
        /// <summary>Her seçili eşya için: warehouse'a girmeden yalnızca Magic Bag'e mi alınacak (kullanıcı seçer).</summary>
        QuantityBox box;
        readonly List<bool> wantedBagOnly;
        readonly List<int> wantedKeep; // üstte kalacak adet; 0 = hepsi gider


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
            DevLog.Write("Depo", "StoreTask oluşturuldu: istemci=" + game.Client() + " ölçekX=" + ResolutionContext.ScaleX.ToString("0.###") + " ölçekY=" + ResolutionContext.ScaleY.ToString("0.###")
                + " UiScale(profil)=" + profile.UiScale + " envanterTuşu=" + profile.InventoryKey + " deneme=" + profile.DryRun + " depolanacakEşya=" + profile.Items.Count(i => i.Store));

            Finder.UiScale = profile.UiScale;
            dryRun = profile.DryRun;
            // InventoryKey VIP key'li oyunlarda kullanılır; opsiyonel olduğu için boşsa Varsayılan 'I' tuşu
            inventoryKey = profile.InventoryKeyOrDefault();
            wanted = profile.Items.Where(i => i.Store).Select(i => Vision.FromBase64(i.Icon)).ToList();
            wantedBagOnly = profile.Items.Where(i => i.Store).Select(i => i.MagicBagOnly).ToList();
            wantedKeep = profile.Items.Where(i => i.Store).Select(i => i.MagicBagOnly ? 0 : Math.Max(0, i.KeepCount)).ToList(); // bag yığını bölmez
            kept = profile.Items.Where(i => !i.Store).Select(i => Vision.FromBase64(i.Icon)).ToList();
            trash = profile.Items.Where(i => i.Trash && !i.Store).Select(i => Vision.FromBase64(i.Icon)).ToList();
            trashFree = profile.TrashFreeWeight > 0 ? profile.TrashFreeWeight : 25.0;
            // Liste boşsa (tarama yapılmadı) hiçbir eşyanın "kalsın" mı "gitsin" mi olduğu bilinmez: her şeyi taşımak tehlikeli, kapalı say.
            moveOthers = profile.MoveOthers && profile.Items.Count > 0;
            DevLog.Write("Depo", "Listede olmayan eşyalar: " + (moveOthers ? "otomatik taşınacak (VIP, sonra Magic Bag); kalacak eşya türü=" + kept.Count : "dokunulmayacak") + " (ayar=" + profile.MoveOthers + ", liste=" + profile.Items.Count + ")");
        }



        /// <summary>
        /// Runs the store task asynchronously.
        /// </summary>
        /// <param name="cancellationToken">Token to monitor for cancellation.</param>
        /// <returns>A task result.</returns>
        protected override async Task<TaskResult> RunAsync(CancellationToken cancellationToken)
        {
            if (!CheckFull && ((wanted.Count == 0 && !moveOthers && trash.Count == 0) || (WeightOnly && trash.Count == 0)))
            {
                return new TaskResult(TaskState.Completed, "Taşınacak ya da çöpe atılacak eşya seçilmemiş.");
            }

            game.PauseLog = log;
            try
            {
                log("Store task started.");
                if (dryRun)
                    log("DENEME MODU AÇIK: hiçbir eşya taşınmayacak, sadece ne yapılacağı yazılacak. Gerçekten taşımak için 'Deneme modu' kutusunun işaretini kaldırın.");
                
                // Check cancellation
                cancellationToken.ThrowIfCancellationRequested();

                bool wasOpen = WeightOnly && Find("inventory") != null;
                OpenInventory();
                // Ağırlık kontrolü VIP/Magic Bag aktarımından bağımsızdır: key olmasa da, taşınacak eşya olmasa da çalışır.
                if (!CheckOnly) TrashHeavy();
                if (WeightOnly || CheckOnly)
                {
                    ReadAllFull();
                    if (!wasOpen) CloseInventory();
                    return new TaskResult(TaskState.Completed, "Ağırlık kontrolü bitti.");
                }
                if (wanted.Count == 0 && !moveOthers)
                {
                    ReadAllFull();
                    CloseInventory();
                    return new TaskResult(TaskState.Completed, "Ağırlık kontrolü bitti.");
                }
                if (CountWanted() == 0)
                {
                    log("Çantada depolanacak seçili eşya yok.");
                    ReadAllFull();
                    CloseInventory();
                    return new TaskResult(TaskState.Completed, "Çantada depolanacak eşya yok.");
                }

                int warehouseable = CountWarehouseable();
                if (warehouseable > 0) ToWarehouse();
                else DevLog.Write("Depo", "Warehouse'a girebilecek eşya yok (hepsi 'yalnızca Magic Bag'): warehouse atlanıyor.");

                OpenInventory();
                await ToMagicBagsAsync(cancellationToken);
                ReadAllFull();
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
                DevLog.Error("Depo", ex);
                log($"Store task error: {ex.Message}");
                return new TaskResult(TaskState.Failed, $"Store task hatası: {ex.Message}", ex);
            }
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
        void ClickToClose(string window, Func<Point> button)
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

        /// <summary>
        /// Scans the inventory for icons.
        /// </summary>
        /// <returns>List of found bitmaps.</returns>
        public List<ScannedItem> Scan()
        {
            // Eğer envanter zaten kapalıysa aç
            bool wasOpen = Find("inventory") != null;
            DevLog.Write("Tarama", "Başlangıç: envanter zaten açık=" + wasOpen);
            if (!wasOpen) OpenInventory();

            // OpenInventory zaten pencere görünene kadar bekledi; ek bekleme yok.
            game.Park();
            game.Wait(60); // imleç vurgusu kalksın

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
                log("Tarama: ekran " + frame.Width + "x" + frame.Height + ", arayüz ölçeği " + inventory.Scale.ToString("0.###") + ", envanter başlığı " + inventory.At.X + "," + inventory.At.Y + ".");

                var icons = new List<Bitmap>();
                int slotNo = 0;
                foreach (var slot in Layout.InventorySlots)
                {
                    slotNo++;
                    var at = Inv(slot);
                    int half = (int)Math.Round(Vision.IconSize * inventory.Scale) / 2;
                    if (at.X - half < 0 || at.Y - half < 0 || at.X + half > frame.Width || at.Y + half > frame.Height)
                    {
                        DevLog.Write("Tarama", "Yuva " + slotNo + " KARE DIŞINDA: merkez=" + at + " yarıçap=" + half + " kare=" + frame.Width + "x" + frame.Height + " (Layout/ölçek hesabı yanlış olabilir)");
                    }
                    var icon = Vision.Icon(frame, at, inventory.Scale);
                    bool empty = Vision.IsEmpty(icon);
                    // Kural: ayrı slottaki eşyalar her zaman ayrı eşyadır (aynı simgeli iki Tomahawk bile farklı olabilir: MP Rec / HP Rec).
                    DevLog.Write("Tarama", "Yuva " + slotNo.ToString("00") + " kayıt=" + slot + " ekran=" + at + " => " + (empty ? "boş" : "eşya #" + (icons.Count + 1)));
                    if (empty)
                        icon.Dispose();
                    else
                    {
                        icons.Add(icon);
                    }
                }
                DevLog.Write("Tarama", "Bitti: " + icons.Count + " dolu slot (her biri ayrı eşya).");

                var result = new List<ScannedItem>();
                for (int i = 0; i < icons.Count; i++)
                {
                    result.Add(new ScannedItem { Icon = icons[i] });
                }
                game.Park();

                if (!wasOpen) CloseInventory();
                return result;
            }
        }

        Point Inv(Point recorded) { return Layout.Map(recorded, Layout.InventoryTitle, inventory); }
        Point Ware(Point recorded) { return Layout.Map(recorded, Layout.WarehouseTitle, warehouse); }

        /// <summary>
        /// Transfers items to the warehouse.
        /// </summary>
        public void ToWarehouse()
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
            Match? open = again ? Find("warehouse") : null;
            if (again && open == null) OpenInventory();
            try
            {
                if (open == null) game.Click(Inv(Layout.Chest));
                warehouse = open ?? WaitFor("warehouse", true, 20).Value;
            }
            catch (InvalidOperationException)
            {
                if (plan != game.Pauses) throw new Game.PlanChangedException();
                // VIP key yok/süresi bitmiş: pencere hiç açılmaz. Görevi bozma, eşyalar Magic Bag'e gitsin.
                log("VIP warehouse açılmadı (VIP key yok olabilir): Magic Bag'e geçiliyor.");
                return;
            }
            box = new QuantityBox(game, warehouse);
            // Yuvaları tek tek (park + 200 ms bekleme + tam kare) okumak ~5 sn sürüyordu. İmleç bir kez park edilip tek kare alınır;
            // yuvalar aynı kareden okunur (aktarım yapılan yuva dışındakiler değişmez, sıradaki yuvalar etkilenmez).
            Bitmap snapshot = Snapshot(120, out plan);
            if (Find("warehouse") == null) { snapshot.Dispose(); throw new Game.PlanChangedException(); }
            int room = CountEmpty(snapshot, Layout.WarehouseSlots.Select(Ware), warehouse.Scale), refused = 0;
            DevLog.Write("Depo", "VIP deposunda boş yuva: " + room);
            var stay = wantedKeep.ToArray(); // aynı eşyanın yığınları arasında paylaşılır
            foreach (var recorded in Layout.WarehouseInventorySlots)
            {
                Point slot = Ware(recorded);
                using (var icon = Vision.Icon(snapshot, slot, warehouse.Scale))
                {
                    if (!IsWanted(icon)) continue;
                    if (BagOnly(icon)) { DevLog.Write("Depo", "Yalnızca Magic Bag eşyası warehouse'a gönderilmiyor: " + slot); continue; }
                    if (dryRun) { log("DENEME: VIP'e sağ tıklanacaktı " + slot + (KeepOf(icon) > 0 ? " (üstte " + KeepOf(icon) + " adet kalacak)" : "")); continue; }
                    int which = WantedIndex(icon);
                    if (which >= 0 && stay[which] > 0) { if (MovePart(snapshot, slot, ref stay[which], plan)) room--; continue; }
                    game.WithPlan(plan, () => game.RightClick(slot));
                    if (!Quantity(slot, warehouse.Scale, true))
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
            ClickToClose("warehouse", () => Ware(Layout.CloseWarehouse));
        }

        /// <summary>
        /// Yığının, üstte kalacak adetten fazlasını VIP'e koyar. stay: bu eşyadan daha kaç adet üstte kalmalı (kalan düşülür).
        /// Sayı okunamaz ya da yazılamazsa yığına dokunulmaz. VIP'e bir şey konduysa true.
        /// </summary>
        bool MovePart(Bitmap snapshot, Point slot, ref int stay, int plan)
        {
            if (QuantityBox.ShowsOne(snapshot, slot, warehouse.Scale)) { stay--; DevLog.Write("Depo", "Tek adet, üstte kalıyor: " + slot); return false; }
            SkillPage.Hold = true; // skill/pot rakamları kutuya yazılmasın
            try
            {
                game.WithPlan(plan, () => game.RightClick(slot));
                game.Wait(120); // imleç hemen çekilirse oyun tıklamayı yutuyor
                game.Park();
                bool opened = box.WaitOpen();
                if (plan != game.Pauses) { if (opened) box.Cancel(); throw new Game.PlanChangedException(); } // kutu yarım okunabilir: baştan
                if (!opened) { DevLog.Write("Depo", "Miktar kutusu açılmadı " + slot + ": yığın değil ya da depolanamıyor."); return Left(slot, warehouse.Scale, 100); }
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
            finally { SkillPage.Hold = false; }
        }

        /// <summary>
        /// Transfers items to magic bags.
        /// </summary>
        public async Task ToMagicBagsAsync(CancellationToken cancellationToken)
        {
            while (true)
                try { BagPass(cancellationToken); return; }
                catch (Game.PlanChangedException) { log("Magic Bag aktarımına ekrana yeniden bakılarak devam ediliyor."); OpenInventory(); }
        }

        void BagPass(CancellationToken cancellationToken)
        {
            if (CountSlots(ForBag) == 0 || !OpenBagPanel()) return;
            int plan = game.Pauses; // bundan sonra beklenirse envanter/panel kapanmış, sekme değişmiş olabilir: her okumadan sonra bakılır
            Action check = () => { if (plan != game.Pauses) throw new Game.PlanChangedException(); };
            for (int bag = 0; bag < 3; bag++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (CountSlots(ForBag) == 0) return;
                check();
                // Yuvaları tek tek (park + bekleme + yakalama) okumak yavaştı: bag takılı mı bakılır, sekmeye geçilir, tek kareden
                // hem boş yuvalar hem taşınacak eşyalar okunur. Taşıma yalnızca kendi yuvasını değiştirir; kalan yuvalar aynı kareden geçerlidir.
                using (var look = Snapshot(120))
                using (var icon = Vision.Icon(look, Inv(Layout.MagicBags[bag]), inventory.Scale))
                    if (!Vision.IsColorful(icon)) { check(); DevLog.Write("Depo", "Bag" + (bag + 1) + " takılı değil, atlandı."); continue; }

                game.WithPlan(plan, () => game.Click(Inv(Layout.MagicBagTabs[bag])));
                Queue<Point> free;
                var sources = new List<Point>();
                using (var frame = Snapshot(150))
                {
                    free = new Queue<Point>(Layout.MagicBagSlots.Select(Inv)
                        .Where(s => { using (var i = Vision.Icon(frame, s, inventory.Scale)) return Vision.IsEmpty(i); }).ToList());
                    foreach (var recorded in Layout.InventorySlots)
                    {
                        Point slot = Inv(recorded);
                        using (var icon = Vision.Icon(frame, slot, inventory.Scale))
                            if (ForBag(icon)) sources.Add(slot);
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
                    bool moved = Quantity(slot, inventory.Scale, false);
                    if (!moved) { game.WithPlan(plan, () => game.Drag(slot, target)); moved = Quantity(slot, inventory.Scale, false); } // sürükleme yutulmuş olabilir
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
            int left = CountSlots(ForBag);
            if (left > 0) log(left + " seçili eşya çantada kaldı: Magic Bag takılı değil ya da yeri yok.");
        }

        /// <summary>
        /// CheckFull istendiyse AllFull'u belirler: çantada, takılı her Magic Bag'de ve VIP deposunda tek boş yuva kalmadıysa true.
        /// Ucuzdan pahalıya bakılır; biri boşsa ötekiler açılmaz. Takılı olmayan bag ve açılmayan VIP (key yok) "yer yok" sayılır.
        /// </summary>
        void ReadAllFull()
        {
            if (!CheckFull) return;
            int plan;
            do { plan = game.Pauses; AllFull = false; ReadAllFullOnce(); }
            while (plan != game.Pauses); // araya bekleme girdiyse okunanlara güvenilmez: yanlışlıkla Town atılmasın
        }

        void ReadAllFullOnce()
        {
            OpenInventory();
            int free = CountSlots(Vision.IsEmpty);
            if (free > 0) { log("Town şartı yok: çantada " + free + " boş yuva var."); return; }

            if (!OpenBagPanel()) return; // görülmeyen bag dolu sayılmaz
            for (int bag = 0; bag < Layout.MagicBags.Length; bag++)
            {
                using (var look = Snapshot(120))
                using (var icon = Vision.Icon(look, Inv(Layout.MagicBags[bag]), inventory.Scale))
                    if (!Vision.IsColorful(icon)) continue;
                game.Click(Inv(Layout.MagicBagTabs[bag]));
                using (var frame = Snapshot(250)) free = CountEmpty(frame, Layout.MagicBagSlots.Select(Inv), inventory.Scale);
                if (free > 0) { log("Town şartı yok: Bag" + (bag + 1) + " içinde " + free + " boş yuva var."); return; }
            }

            game.Click(Inv(Layout.Chest));
            try { warehouse = WaitFor("warehouse", true, 20).Value; }
            catch (InvalidOperationException)
            {
                log("Çanta ve Magic Bag'ler dolu, VIP deposu açılmadı (key yok sayıldı): hepsi dolu.");
                AllFull = true;
                return;
            }
            using (var frame = Snapshot(300)) free = CountEmpty(frame, Layout.WarehouseSlots.Select(Ware), warehouse.Scale);
            ClickToClose("warehouse", () => Ware(Layout.CloseWarehouse));
            AllFull = free == 0;
            log(AllFull ? "Çanta, Magic Bag'ler ve VIP deposu tamamen dolu." : "Town şartı yok: VIP deposunda " + free + " boş yuva var.");
        }

        /// <summary>Verilen ekran noktalarındaki yuvalardan boş olanların sayısı.</summary>
        public static int CountEmpty(Bitmap frame, IEnumerable<Point> slots, double scale)
        {
            return slots.Count(s => { using (var i = Vision.Icon(frame, s, scale)) return Vision.IsEmpty(i); });
        }

        /// <summary>
        /// Magic Bag paneli envanterin solunda açılıp kapanır. Kapalıyken bag yuvalarının yerinde oyun sahnesi görünür ve "dolu"
        /// sanılırdı: bag'lere bakmadan önce panel açılır. Açılamazsa false.
        /// </summary>
        bool OpenBagPanel()
        {
            int plan = game.Pauses;
            for (int attempt = 1; attempt <= 4; attempt++)
            {
                if (plan != game.Pauses) { plan = game.Pauses; OpenInventory(); attempt = 1; } // beklerken envanter kapanmış olabilir
                bool? open;
                using (var frame = Snapshot(150)) open = BagPanelOpen(frame, inventory);
                DevLog.Write("Depo", "Magic Bag paneli: " + (open == null ? "ok okunamadı" : open.Value ? "açık" : "kapalı") + " (deneme " + attempt + "/4)");
                if (plan != game.Pauses) continue;
                if (open == true) return true;
                if (open == false) game.Click(Inv(Layout.BagPanelArrow));
                game.Wait(250);
            }
            log("Magic Bag paneli açılamadı: Magic Bag'lere bakılmadı.");
            return false;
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

        /// <summary>İmleci park edip kısa bekledikten sonra tam kare alır.</summary>
        Bitmap Snapshot(int settleMs) { int plan; return Snapshot(settleMs, out plan); }

        /// <summary>plan: karenin alındığı andaki bekleme sayısı; kareye göre yapılacak girdi WithPlan ile bununla gönderilir.</summary>
        Bitmap Snapshot(int settleMs, out int plan)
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

        bool IsTrash(Bitmap icon) { return !Vision.IsEmpty(icon) && trash.Any(t => Vision.SameItem(t, icon)); }

        /// <summary>
        /// Ağırlık kapasiteye yaklaştıysa (kapasite - mevcut &lt;= trashFree) "çöpe at" eşyalarını oyundaki gibi atar:
        /// eşyayı envanterdeki çöp kutusuna sürükler, çıkan pencerede Confirm'e basar. Ağırlık yeterince düşünce ya da atılacak eşya kalmayınca durur.
        /// TrashAll ise ağırlığa bakılmadan (ağırlık okunamasa da) işaretli eşyaların hepsi atılır.
        /// Ağırlık okunamazsa hiçbir şey atılmaz.
        /// </summary>
        void TrashHeavy()
        {
            if (trash.Count == 0) return;
            for (int round = 1; round <= 30; round++)
            {
                string weight = "";
                if (!TrashAll)
                {
                    double current, capacity;
                    if (!ReadWeightStable(out current, out capacity)) { log("Ağırlık okunamadı (" + Weight.LastTrace + "): çöpe atma yapılmadı."); return; }
                    double free = capacity - current;
                    weight = " (ağırlık " + current.ToString("0.0") + "/" + capacity.ToString("0.0") + ", boş " + free.ToString("0.0") + ")";
                    DevLog.Write("Ağırlık", "Tur " + round + weight + " eşik=" + trashFree.ToString("0.0"));
                    if (free > trashFree) { if (round == 1) log("Ağırlık yeterli" + weight + ": çöpe atılmayacak."); return; }
                }

                OpenInventory(); // tur arasında beklendiyse kapanmış olabilir
                Point? slot = null; int plan;
                using (var frame = Snapshot(100, out plan))
                    foreach (var recorded in Layout.InventorySlots)
                    {
                        Point p = Inv(recorded);
                        using (var icon = Vision.Icon(frame, p, inventory.Scale))
                            if (IsTrash(icon)) { slot = p; break; }
                    }
                if (slot == null)
                {
                    DevLog.Write("Ağırlık", "Çantada çöpe atılacak eşya yok/kalmadı (tur " + round + ").");
                    if (!TrashAll) log("Ağırlık dolu" + weight + " ama çöpe atılacak eşya çantada kalmadı.");
                    return;
                }
                if (dryRun) { log("DENEME: " + slot.Value + " çöpe atılacaktı" + weight + "."); return; }
                try { if (!DestroyItem(slot.Value, plan)) return; }
                catch (Game.PlanChangedException)
                {
                    // Başka eşya yok edilmesin: pencere açıksa vazgeçilir, çantaya yeniden bakılır.
                    using (var frame = game.Capture()) if (DestroyConfirm(frame, inventory) != null) game.Press(Keys.Escape);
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
                using (var frame = Snapshot(i == 0 ? 100 : 80)) ok = Weight.TryRead(frame, inventory, out c, out k);
                if (ok && c == lastCurrent && k == lastCapacity) { current = c; capacity = k; return true; }
                if (ok) { lastCurrent = c; lastCapacity = k; } else { lastCurrent = lastCapacity = -1; }
            }
            try
            {
                using (var frame = game.Capture())
                {
                    int s = (int)Math.Round(inventory.Scale);
                    var area = new Rectangle(inventory.At.X - 100, inventory.At.Y + 230, 260, 80);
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
            Point bin = Inv(Layout.TrashSlot);
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                game.WithPlan(plan, () => game.Drag(slot, bin));
                Point? confirm = null;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (confirm == null && watch.ElapsedMilliseconds < 1500)
                {
                    game.Wait(100);
                    using (var frame = game.Capture()) confirm = DestroyConfirm(frame, inventory);
                }
                DevLog.Write("Ağırlık", "Çöp kutusuna sürükleme " + attempt + "/2: " + slot + " -> " + bin + ", Confirm=" + (confirm == null ? "GÖRÜLMEDİ" : confirm.Value.ToString()) + " (" + watch.ElapsedMilliseconds + " ms)");
                if (confirm == null) continue;
                for (int click = 1; click <= 3; click++)
                {
                    game.WithPlan(plan, () => game.Click(confirm.Value, 150));
                    game.Park();
                    game.Wait(400);
                    using (var frame = game.Capture())
                        if (DestroyConfirm(frame, inventory) == null) return Left(slot, inventory.Scale, 100);
                    DevLog.Write("Ağırlık", "Pencere hâlâ açık (Confirm tıklaması " + click + "/3).");
                }
                break;
            }
            SaveDebug("debug_destroy.png");
            using (var frame = game.Capture())
                if (DestroyConfirm(frame, inventory) != null) game.Press(Keys.Escape);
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

        bool IsWanted(Bitmap icon)
        {
            if (Vision.IsEmpty(icon)) return false;
            if (wanted.Any(w => Vision.SameItem(w, icon))) return true;
            // Listede hiç olmayan (taramadan sonra gelen) eşya: "kalsın" diye işaretlenmediyse taşınır.
            return moveOthers && !kept.Any(k => Vision.SameItem(k, icon));
        }

        /// <summary>Seçili eşya yalnızca Magic Bag'e alınacaksa true (warehouse'a girmez).</summary>
        bool BagOnly(Bitmap icon)
        {
            for (int i = 0; i < wanted.Count; i++)
                if (Vision.SameItem(wanted[i], icon)) return wantedBagOnly[i];
            return false;
        }

        int WantedIndex(Bitmap icon) { return wanted.FindIndex(w => Vision.SameItem(w, icon)); }
        int KeepOf(Bitmap icon) { int i = WantedIndex(icon); return i < 0 ? 0 : wantedKeep[i]; }

        /// <summary>Magic Bag'e gidebilir mi? Bag yığını bölmeden alır: bir kısmı üstte kalacak eşya oraya gitmez.</summary>
        bool ForBag(Bitmap icon) { return IsWanted(icon) && KeepOf(icon) == 0; }

        /// <summary>Çantadaki, warehouse'a girebilecek (yalnızca-Magic-Bag olmayan) seçili eşya sayısı.</summary>
        int CountWarehouseable() { return CountSlots(i => IsWanted(i) && !BagOnly(i)); }

        /// <summary>
        /// Counts wanted items in inventory.
        /// </summary>
        /// <returns>Count of wanted items.</returns>
        public int CountWanted()
        {
            return CountSlots(IsWanted);
        }

        /// <summary>Çanta yuvalarından koşulu sağlayanları sayar (tek ekran karesi üzerinden).</summary>
        int CountSlots(Func<Bitmap, bool> condition)
        {
            int before = game.Pauses;
            var frame = Snapshot(120);
            if (before != game.Pauses) { frame.Dispose(); OpenInventory(); frame = Snapshot(120); } // beklerken kapanmış olabilir
            using (frame)
                return Layout.InventorySlots.Count(s => { using (var i = Vision.Icon(frame, Inv(s), inventory.Scale)) return condition(i); });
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

        /// <summary>ConfirmQuantity süresince skill/pot tuşları bekletilir: rakam tuşu açık miktar kutusuna yazılıp adedi değiştirirdi.</summary>
        bool Quantity(Point slot, double scale, bool asks)
        {
            SkillPage.Hold = true;
            try { return ConfirmQuantity(slot, scale, asks); }
            finally { SkillPage.Hold = false; }
        }

        /// <summary>
        /// Taşıma sonrası: eşya yuvadan çıktıysa tamam. VIP'te yığınlar için "Please enter the quantity" kutusu açılır (varsayılan: hepsi);
        /// kutu görülünce Confirm'e fareyle basılır. Klavye kullanılmaz: kutu yokken Enter sohbeti açar, sonraki tuşlar oraya yazılırdı.
        /// Magic Bag'e yığın kutusuz, bütün olarak gider (asks = false).
        /// </summary>
        bool ConfirmQuantity(Point slot, double scale, bool asks)
        {
            if (Left(slot, scale, 120)) return true;
            if (!asks) return Left(slot, scale, 300);

            if (!box.WaitOpen())
            {
                bool gone = Left(slot, scale, 50); // kutusuz ama geç gitmiş olabilir
                if (!gone) DevLog.Write("Depo", "Eşya hâlâ yuvada " + slot + ", miktar kutusu da açılmadı: oyun taşımadı (yer yok/depolanamaz).");
                return gone;
            }
            bool left = box.Confirm() && Left(slot, scale, 150);
            DevLog.Write("Depo", "Miktar kutusu onaylandı " + slot + ": " + (left ? "eşya gitti." : "eşya gitmedi."));
            return left;
        }

        /// <summary>
        /// Finds a window by name.
        /// </summary>
        /// <param name="window">The window name to find.</param>
        /// <param name="searchEverywhere">Whether to search everywhere.</param>
        /// <returns>The match, or null.</returns>
        Match? Find(string window, bool searchEverywhere = false)
        {
            using (var frame = game.Capture())
            {
                // Tüm bölgeyi taramak ~2,3 sn sürüyor; yalnızca istenirse yapılır.
                var match = FindWindow(frame, window, (size, scales) => HintArea(size, window, scales), searchEverywhere);
                if (match != null && window == "inventory") inventory = match.Value;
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

        // Shared last-seen cache

    }
}