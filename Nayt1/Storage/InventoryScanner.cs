using System;
using System.Collections.Generic;
using System.Drawing;

namespace Nayt1
{
    /// <summary>Çantayı okuyup dolu yuvalardaki eşyaların simgelerini çıkarır.</summary>
    public class InventoryScanner
    {
        readonly Game game;
        readonly StorageScreen screen;
        readonly Action<string> log;

        public InventoryScanner(Game game, StorageScreen screen, Action<string> log) { this.game = game; this.screen = screen; this.log = log; }

        /// <summary>
        /// Scans the inventory for icons.
        /// </summary>
        /// <returns>List of found bitmaps.</returns>
        public List<ScannedItem> Scan()
        {
            // Eğer envanter zaten kapalıysa aç
            bool wasOpen = screen.Find("inventory") != null;
            DevLog.Write("Tarama", "Başlangıç: envanter zaten açık=" + wasOpen);
            if (!wasOpen) screen.OpenInventory();

            // OpenInventory zaten pencere görünene kadar bekledi; ek bekleme yok.
            game.Park();
            game.Wait(60); // imleç vurgusu kalksın

            // Tek bir ekran görüntüsü alıp tüm slotları ondan oku (performans)
            using (var frame = game.Capture())
            {
                // Inventory match'i yoksa (ilk kez açılıyorsa) şimdi bulmaya çalış
                if (screen.Inventory.At == default(Point))
                {
                    var match = screen.Find("inventory");
                    if (match == null)
                    {
                        if (!wasOpen) screen.CloseInventory();
                        throw new InvalidOperationException("Envanter penceresi bulunamadı. Ekranda envanter görünmüyor.");
                    }
                    screen.Inventory = match.Value;
                }
                log("Tarama: ekran " + frame.Width + "x" + frame.Height + ", arayüz ölçeği " + screen.Inventory.Scale.ToString("0.###") + ", envanter başlığı " + screen.Inventory.At.X + "," + screen.Inventory.At.Y + ".");

                var icons = new List<Bitmap>();
                int slotNo = 0;
                foreach (var slot in Layout.InventorySlots)
                {
                    slotNo++;
                    var at = screen.Inv(slot);
                    int half = (int)Math.Round(Vision.IconSize * screen.Inventory.Scale) / 2;
                    if (at.X - half < 0 || at.Y - half < 0 || at.X + half > frame.Width || at.Y + half > frame.Height)
                    {
                        DevLog.Write("Tarama", "Yuva " + slotNo + " KARE DIŞINDA: merkez=" + at + " yarıçap=" + half + " kare=" + frame.Width + "x" + frame.Height + " (Layout/ölçek hesabı yanlış olabilir)");
                    }
                    var icon = Vision.Icon(frame, at, screen.Inventory.Scale);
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

                if (!wasOpen) screen.CloseInventory();
                return result;
            }
        }
    }
}
