using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>VIP KEY sekmesindeki eşya listesi.</summary>
    public partial class Form1
    {
        void WireGrid()
        {
            // Seçenekler tek yerde (ItemChoice); hangi eşyanın nereye gideceğine kullanıcı karar verir.
            choiceColumn.Items.Clear();
            choiceColumn.Items.AddRange(ItemChoice.All);
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "keepColumn", HeaderText = "Üstte kalacak adet", FillWeight = 26, MaxInputLength = 5,
                ToolTipText = "VIP'e aktarırken üstünüzde kalacak adet (yığınlar için).\n0 = hepsi VIP'e gider. 0'dan büyükse bu eşya Magic Bag'e gitmez."
            });

            // Açılır liste tek tıkla açılsın: hücreye girince düzenleme başlar ve liste kendiliğinden açılır.
            // (Varsayılan davranışta hücre seçmek, düzenlemeye girmek ve listeyi açmak 3 ayrı tıktı.)
            grid.EditMode = DataGridViewEditMode.EditOnEnter;
            grid.CellEnter += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != choiceColumn.Index) return;
                BeginInvoke((Action)(() =>
                {
                    if (grid.CurrentCell == null || grid.CurrentCell.ColumnIndex != choiceColumn.Index) return;
                    var combo = grid.EditingControl as ComboBox;
                    if (combo != null && !combo.DroppedDown) combo.DroppedDown = true;
                }));
            };
            grid.DataError += (s, e) => { DevLog.Error("Liste", e.Exception, "DataGridView hücre hatası satır=" + e.RowIndex + " sütun=" + e.ColumnIndex); e.ThrowException = false; };

            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                var row = grid.Rows[e.RowIndex];
                var item = (Item)row.Tag;
                if (item == null) return;
                item.Label = row.Cells[1].Value as string;
                ItemChoice.Apply(item, row.Cells[2].Value as string);
                int keep;
                item.KeepCount = int.TryParse(Convert.ToString(row.Cells[3].Value), out keep) ? Math.Max(0, Math.Min(99999, keep)) : 0;
                DevLog.Write("Liste", "Eşya güncellendi: etiket='" + item.Label + "' seçim='" + ItemChoice.Of(item) + "' üstte kalacak=" + item.KeepCount);
                Save();
            };
        }

        void ShowItems()
        {
            grid.Rows.Clear();
            foreach (var item in profile.Items)
            {
                int i = grid.Rows.Add(Vision.FromBase64(item.Icon), item.Label, ItemChoice.Of(item), item.KeepCount);
                grid.Rows[i].Tag = item;
            }
        }

        /// <summary>
        /// Listeyi her taramada baştan kurar: yalnızca çantada şu an görülen eşyalar listelenir (çanta sırasıyla).
        /// Daha önce listede olan eşyanın etiketi ve seçimi korunur; çantada artık olmayanlar listeden düşer.
        /// </summary>
        void ApplyScan(List<ScannedItem> found)
        {
            var previous = profile.Items;
            var rebuilt = new List<Item>();
            int fresh = 0;
            foreach (var scanned in found)
            {
                Item item = previous.FirstOrDefault(x => !rebuilt.Contains(x) && Vision.SameItem(Vision.FromBase64(x.Icon), scanned.Icon));
                if (item == null)
                {
                    item = new Item { Icon = Vision.ToBase64(scanned.Icon), Label = "yeni" };
                    fresh++;
                }
                rebuilt.Add(item);
            }
            int dropped = previous.Count(p => !rebuilt.Contains(p));
            profile.Items = rebuilt;
            Save();
            ShowItems();
            DevLog.Write("Liste", "Liste baştan kuruldu: " + rebuilt.Count + " eşya (" + fresh + " yeni, " + dropped + " çantadan çıktığı için listeden düştü).");
            Log(found.Count + " farklı eşya listelendi: " + fresh + " yeni, " + (found.Count - fresh) + " önceden bilinen" + (dropped > 0 ? ", " + dropped + " eşya çantada olmadığı için listeden çıktı" : "")
                + ".");
        }
    }
}
