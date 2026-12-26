using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Nayt1
{
    /// <summary>1920x1080 kayıttaki noktalar. Ekranda bulunan pencere başlığına göre taşınır.</summary>
    /// <remarks>
    /// Noktalar KAYIT koordinatındadır (ölçeklenmez). Ölçekleme yalnızca Map içinde, başlığın
    /// bulunduğu Match.Scale ile yapılır; böylece arayüz ekranla ölçeklense de ölçeklenmese de doğru çalışır.
    /// </remarks>
    public static class Layout
    {
        public static readonly Point InventoryTitle = new Point(1665, 94);
        public static readonly Point WarehouseTitle = new Point(1650, 32);
        public static readonly Point Chest = new Point(1575, 337);
        public static readonly Point CloseInventory = new Point(1885, 101);
        public static readonly Point CloseWarehouse = new Point(1896, 35);
        /// <summary>Envanterdeki çöp kutusu yuvası (ekipman bölümünün sağ altı): eşya buraya bırakılınca "destroy" penceresi açılır.</summary>
        public static readonly Point TrashSlot = new Point(1869, 376);
        /// <summary>"Would you like to destroy this item?" penceresinin Confirm düğmesi (envanterin üstünde açılır).</summary>
        public static readonly Point DestroyConfirm = new Point(1655, 399);
        /// <summary>Envanterin sol kenarındaki ok: Magic Bag panelini açar/kapatır (◄ kapalı, ► açık).</summary>
        public static readonly Point BagPanelArrow = new Point(1541, 270);

        public static Point[] InventorySlots { get { return Grid(1576, 441, 49.1, 49.2, 7, 4); } }
        public static Point[] WarehouseInventorySlots { get { return Grid(1560, 380, 50, 50.2, 7, 4); } }
        /// <summary>VIP deposunun kendi yuvaları (soldaki 6x8 ızgara, tek sayfa).</summary>
        public static Point[] WarehouseSlots { get { return Grid(1212, 80, 51, 51, 6, 8); } }
        public static Point[] MagicBags { get { return new[] { new Point(1373, 328), new Point(1431, 328), new Point(1490, 328) }; } }
        public static Point[] MagicBagTabs { get { return new[] { new Point(1377, 377), new Point(1430, 379), new Point(1483, 379) }; } }
        public static Point[] MagicBagSlots { get { return Grid(1380, 421, 48.5, 50.7, 3, 4); } }

        /// <summary>Pencere adına göre kayıttaki başlık konumu ("inventory" / "warehouse").</summary>
        public static Point TitleOf(string window) { return window == "inventory" ? InventoryTitle : WarehouseTitle; }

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
}
