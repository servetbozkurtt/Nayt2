using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;


namespace Nayt1
{
    /// <summary>Taramada bulunan farklı bir eşya: simgesi ve ipucundan okunan depolama kuralı.</summary>
    public class ScannedItem
    {
        public Bitmap Icon;
        /// <summary>"Cannot be traded, sold or stored": warehouse/VIP'e girmez, yalnızca Magic Bag.</summary>
        public bool CannotStore;
        /// <summary>Bu oturumda daha önce görüldüyse true (ipucu tekrar okunmadı, önbellekteki kural geçerli).</summary>
        public bool AlreadyKnown;
    }

    /// <summary>
    /// Task that manages storing items from inventory to warehouse and magic bags.
    /// </summary>
    public class StoreTask : TaskBase
    {
        readonly Keys inventoryKey;
        readonly bool dryRun;
        readonly List<Bitmap> wanted;
        /// <summary>Her seçili eşya için: warehouse'a girmeden yalnızca Magic Bag'e mi alınacak (kullanıcı seçti ya da ipucu depolanamaz dedi).</summary>
        readonly List<bool> wantedBagOnly;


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
            wantedBagOnly = profile.Items.Where(i => i.Store).Select(i => i.MagicBagOnly || i.CannotStore).ToList();
            foreach (var i in profile.Items.Where(i => i.Store && i.CannotStore && !i.MagicBagOnly))
                DevLog.Write("Depo", "UYARI: '" + i.Label + "' depolanamaz (ipucu) ama 'Depola' seçili; warehouse'a gönderilmeyecek, yalnızca Magic Bag'e alınacak.");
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
                if (dryRun)
                    log("DENEME MODU AÇIK: hiçbir eşya taşınmayacak, sadece ne yapılacağı yazılacak. Gerçekten taşımak için 'Deneme modu' kutusunun işaretini kaldırın.");
                
                // Check cancellation
                cancellationToken.ThrowIfCancellationRequested();

                OpenInventory();
                if (CountWanted() == 0)
                {
                    log("Çantada depolanacak seçili eşya yok.");
                    CloseInventory();
                    return new TaskResult(TaskState.Completed, "Çantada depolanacak eşya yok.");
                }

                int warehouseable = CountWarehouseable();
                if (warehouseable > 0) ToWarehouse();
                else DevLog.Write("Depo", "Warehouse'a girebilecek eşya yok (hepsi 'yalnızca Magic Bag'): warehouse atlanıyor.");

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
            if (Find("inventory") != null) { DevLog.Write("Depo", "OpenInventory: zaten açık, tuşa basılmadı."); return; }
            // I tuşu aç/kapa yapar: açık envanteri yanlışlıkla kapatmamak için basmadan önce bir kez daha bak.
            game.Wait(120);
            if (Find("inventory") != null) { DevLog.Write("Depo", "OpenInventory: ikinci kontrolde açık bulundu, tuşa basılmadı."); return; }
            DevLog.Write("Depo", "OpenInventory: iki kontrolde de kapalı, " + inventoryKey + " basılıyor.");
            game.Press(inventoryKey);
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
                try { WaitFor(window, false, 15); return; }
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
            game.Wait(100); // imleç vurgusu kalksın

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
                var firstSlot = new List<Point>();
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
                        firstSlot.Add(at);
                    }
                }
                DevLog.Write("Tarama", "Bitti: " + icons.Count + " dolu slot (her biri ayrı eşya).");

                var result = new List<ScannedItem>();
                for (int i = 0; i < icons.Count; i++)
                {
                    var item = new ScannedItem { Icon = icons[i] };
                    item.CannotStore = ReadStoreRule(firstSlot[i], i + 1);
                    result.Add(item);
                }
                game.Park();

                if (!wasOpen) CloseInventory();
                return result;
            }
        }

        /// <summary>
        /// Eşyanın üzerine gelip ipucunu okur. "Cannot be traded, sold or stored" satırı varsa depolanamaz.
        /// ("Cannot be traded or sold" depolanabilir.) Okunamazsa false (normal) varsayılır; kullanıcı elle değiştirebilir.
        /// </summary>
        bool ReadStoreRule(Point slot, int number)
        {
            double s = inventory.Scale;
            var region = new Rectangle(
                inventory.At.X - (int)Math.Round(470 * s), inventory.At.Y - (int)Math.Round(60 * s),
                (int)Math.Round(730 * s), (int)Math.Round(700 * s));
            // İpucu kutusu imleç durunca gecikmeyle çıkar. Sabit 700 ms beklemek yerine: imleci götür, bölgeyi hemen yakala
            // (eski/boş durum), sonra bölge değişip (yeni ipucu çıktı) iki yakalama arasında duruluncaya kadar sık sık bak.
            var watch = System.Diagnostics.Stopwatch.StartNew();
            game.Move(slot);
            var reference = game.Capture(region);
            Bitmap current = null;
            bool changed = false, settled = false;
            int polls = 0;
            while (watch.ElapsedMilliseconds < 800)
            {
                game.Wait(30);
                var next = game.Capture(region);
                polls++;
                double vsRef = Difference(reference, next);
                double vsPrev = current == null ? 100 : Difference(current, next);
                if (current != null) current.Dispose();
                current = next;
                if (vsRef > 1.5) changed = true;
                if (changed && vsPrev < 0.3) { settled = true; break; }
            }
            reference.Dispose();
            using (current)
            {
                int pixels, extent;
                var kind = Vision.ReadRestriction(current, new Rectangle(Point.Empty, current.Size), s, out pixels, out extent);
                DevLog.Write("Tarama", "Eşya #" + number + " ipucu: " + kind + " (kırmızı piksel=" + pixels + ", yazı genişliği=" + extent + ", bekleme=" + watch.ElapsedMilliseconds + " ms, " + polls + " yakalama, "
                    + (settled ? "oturdu" : changed ? "değişti ama oturmadı" : "ipucu çıkmadı (boş ipucu/aynı)") + ")");
                return kind == Vision.Restriction.CannotStore;
            }
        }

        /// <summary>İki aynı boyutlu görüntünün ortalama mutlak renk farkı (seyrek örnekleme; 0-255).</summary>
        static double Difference(Bitmap a, Bitmap b)
        {
            if (a.Size != b.Size) return 255;
            var pa = Vision.Pixels(a); var pb = Vision.Pixels(b);
            long sum = 0; int n = 0;
            for (int i = 0; i + 2 < pa.Length; i += 9) { sum += Math.Abs(pa[i] - pb[i]) + Math.Abs(pa[i + 1] - pb[i + 1]) + Math.Abs(pa[i + 2] - pb[i + 2]); n += 3; }
            return n == 0 ? 0 : (double)sum / n;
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
                    if (BagOnly(icon)) { DevLog.Write("Depo", "Yalnızca Magic Bag eşyası warehouse'a gönderilmiyor: " + slot); continue; }
                    if (dryRun) { log("DENEME: VIP'e sağ tıklanacaktı " + slot); continue; }
                    game.RightClick(slot);
                    if (!ConfirmQuantity(slot, warehouse.Scale, () => Ware(Layout.QuantityConfirm))) { log("VIP çanta almadı (dolu veya kilitli)."); break; }
                    log("VIP'e aktarıldı.");
                }
            }
            ClickToClose("warehouse", () => Ware(Layout.CloseWarehouse));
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
                    if (!Vision.IsColorful(icon)) { DevLog.Write("Depo", "Bag" + (bag + 1) + " takılı değil, atlandı."); continue; }

                game.Click(Inv(Layout.MagicBagTabs[bag]));
                var free = new Queue<Point>(Layout.MagicBagSlots.Select(Inv)
                    .Where(s => { using (var i = Read(s, inventory.Scale)) return Vision.IsEmpty(i); }).ToList());
                DevLog.Write("Depo", "Bag" + (bag + 1) + " boş yuva sayısı: " + free.Count);
                if (free.Count == 0) { log("Bag" + (bag + 1) + " dolu; eşya alınamadı."); continue; }
                foreach (var recorded in Layout.InventorySlots)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (free.Count == 0) { log("Bag" + (bag + 1) + " doldu."); break; }
                    Point slot = Inv(recorded);
                    using (var icon = Read(slot, inventory.Scale))
                    {
                        if (!IsWanted(icon)) continue;
                        Point target = free.Dequeue();
                        if (dryRun) { log("DENEME: Bag" + (bag + 1) + " içine sürüklenecekti " + slot + " -> " + target); continue; }
                        game.Drag(slot, target);
                        if (!ConfirmQuantity(slot, inventory.Scale, null))
                        {
                            log("Bag" + (bag + 1) + " eşyayı almadı.");
                            break;
                        }
                        log("Bag" + (bag + 1) + " içine taşındı.");
                    }
                }
                if (dryRun) return;
            }
            int left = CountWanted();
            if (left > 0) log(left + " seçili eşya çantada kaldı: Magic Bag takılı değil ya da yeri yok.");
        }

        bool IsWanted(Bitmap icon)
        {
            return !Vision.IsEmpty(icon) && wanted.Any(w => Vision.SameItem(w, icon));
        }

        /// <summary>Seçili eşya yalnızca Magic Bag'e alınacaksa true (warehouse'a girmez).</summary>
        bool BagOnly(Bitmap icon)
        {
            for (int i = 0; i < wanted.Count; i++)
                if (Vision.SameItem(wanted[i], icon)) return wantedBagOnly[i];
            return false;
        }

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
            game.Park();
            game.Wait(250);
            using (var frame = game.Capture())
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
        public bool Left(Point slot, double scale, int waitMs = 250)
        {
            game.Wait(waitMs);
            using (var after = Read(slot, scale)) return Vision.IsEmpty(after);
        }

        /// <summary>
        /// Taşıma sonrası: eşya yuvadan çıktıysa tamam. Yığınlarda oyun "kaç tane?" kutusu açar (varsayılan: hepsi),
        /// bu durumda önce Enter (hızlı), olmazsa Confirm'e tıklar (yavaş ama güvenilir). Kutu çıkmadıysa Enter basılmaz
        /// (Enter oyunda sohbeti açar).
        /// </summary>
        bool ConfirmQuantity(Point slot, double scale, Func<Point> confirmButton)
        {
            if (Left(slot, scale, 120)) return true;
            DevLog.Write("Depo", "Eşya yuvadan çıkmadı " + slot + ": miktar kutusu açık olabilir, Enter gönderiliyor.");
            game.Press(Keys.Enter);
            if (Left(slot, scale, 200)) { DevLog.Write("Depo", "Miktar Enter ile onaylandı."); return true; }
            if (confirmButton != null)
            {
                DevLog.Write("Depo", "Enter yetmedi, Confirm düğmesine tıklanıyor.");
                game.Click(confirmButton());
                if (Left(slot, scale, 300)) { DevLog.Write("Depo", "Miktar Confirm ile onaylandı."); return true; }
            }
            DevLog.Write("Depo", "Eşya hâlâ yuvada " + slot + ": taşıma başarısız (hedef dolu/kilitli ya da kutu açılmadı).");
            return false;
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
                var scales = Finder.Scales(frame.Size);
                Point at;
                Match? match = null;
                if (lastSeen.TryGetValue(window, out at))
                    match = Finder.Window(frame, window, scales, at);
                // Önce beklenen yerin dar bölgesi (~0,1 sn). Tüm bölgeyi taramak ~2,3 sn sürüyor; yalnızca istenirse yapılır.
                if (match == null)
                    match = Finder.Window(frame, window, scales, null, HintArea(frame, window, scales));
                if (match == null && searchEverywhere)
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
        /// Pencerenin olması beklenen dar bölge (tam arama 2-3 sn sürüyor, bu ~0.1 sn). Arayüz sağ kenara göre
        /// yerleşiyor: x = ekran genişliği - (1920 - kayıtlı x) * ölçek, y = kayıtlı y * ölçek. Pencere açılırken
        /// kayarak geldiği için yatayda geniş (±100 px), dikeyde dar tutuldu. Bulunamazsa tam aramaya düşülür.
        /// </summary>
        static Rectangle HintArea(Bitmap frame, string window, double[] scales)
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
        public Match? WaitFor(string window, bool visible, int tries = 30)
        {
            DevLog.Write("Depo", "WaitFor(" + window + ", görünür=" + visible + ") başladı");
            var waited = System.Diagnostics.Stopwatch.StartNew();
            game.Park();
            Point? previous = null;
            for (int i = 0; i < tries; i++)
            {
                game.Wait(100);
                // Dar bölge yeter (pencere kayarken bile bölge içinde); tüm bölge taraması (~2,3 sn) yalnızca 2 sn sonra.
                var match = Find(window, visible && i >= 20);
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
        readonly Dictionary<string, Point> lastSeen = new Dictionary<string, Point>();
    }
}