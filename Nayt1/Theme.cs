using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>Pencerenin ortak görünümü: renkler, düğme türleri, kart ve satır düzeni. Renk/boşluk yalnızca burada değişir.</summary>
    public static class Theme
    {
        public static readonly Color Back = Color.FromArgb(241, 244, 248), Card_ = Color.White, Line = Color.FromArgb(214, 220, 228);
        public static readonly Color Ink = Color.FromArgb(31, 41, 55), Muted = Color.FromArgb(100, 112, 130);
        public static readonly Color Header = Color.FromArgb(30, 41, 59), Accent = Color.FromArgb(37, 99, 235), Danger = Color.FromArgb(200, 45, 45);
        public static readonly Font Text = new Font("Segoe UI", 9F), Bold = new Font("Segoe UI Semibold", 9F);

        static readonly float dpi = ReadDpi();
        static float ReadDpi() { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX; }
        /// <summary>96 DPI'daki pikseli bu ekranın ölçeğine çevirir.</summary>
        public static int S(int px) { return (int)Math.Round(px * dpi / 96.0); }

        /// <summary>Düz düğme. fill verilmezse beyaz (ikincil) düğme olur.</summary>
        public static Button Style(Button b, Color? fill = null)
        {
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(S(8), S(2), S(8), S(2));
            b.Margin = new Padding(0, S(2), S(8), S(2));
            b.FlatStyle = FlatStyle.Flat;
            b.Font = fill == null ? Text : Bold;
            b.UseVisualStyleBackColor = false;
            Action paint = () =>
            {
                b.BackColor = !b.Enabled ? Back : fill ?? Card_;
                b.ForeColor = fill == null ? Ink : Color.White;
                b.FlatAppearance.BorderColor = fill == null || !b.Enabled ? Line : fill.Value;
                b.FlatAppearance.MouseOverBackColor = fill == null ? Back : ControlPaint.Light(fill.Value, 0.2f);
            };
            b.EnabledChanged += (s, e) => paint();
            paint();
            return b;
        }

        public static Label Caption(string text)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Muted, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, S(6), 0) };
        }

        /// <summary>Uzun açıklama: verilen genişlikte alt satıra geçer.</summary>
        public static Label Note(string text, int width = 620)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Muted, MaximumSize = new Size(S(width), 0), Margin = new Padding(0, S(4), 0, S(4)) };
        }

        /// <summary>Kontrolleri tek satırda, dikeyde ortalı dizer.</summary>
        public static TableLayoutPanel Row(params Control[] items)
        {
            var row = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = items.Length, RowCount = 1, Margin = new Padding(0, S(2), 0, S(2)) };
            for (int i = 0; i < items.Length; i++)
            {
                items[i].Anchor = AnchorStyles.Left;
                if (!(items[i] is Button) && !(items[i] is Label)) items[i].Margin = new Padding(0, S(2), S(10), S(2));
                row.Controls.Add(items[i], i, 0);
            }
            return row;
        }

        /// <summary>Solda işler, sağda tek düğme (sekmeyi durdur).</summary>
        public static TableLayoutPanel Toolbar(Control right, params Control[] left)
        {
            var bar = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, S(6)) };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.Controls.Add(Row(left), 0, 0);
            right.Margin = new Padding(0, S(4), 0, S(4));
            right.Anchor = AnchorStyles.Right;
            bar.Controls.Add(right, 1, 0);
            return bar;
        }

        /// <summary>Başlıklı beyaz kutu; içindekiler alt alta dizilir.</summary>
        public static TableLayoutPanel Card(string title, params Control[] items)
        {
            var card = new TableLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Card_,
                Padding = new Padding(S(12), S(8), S(12), S(8)), Margin = new Padding(0, 0, 0, S(8))
            };
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            card.Controls.Add(new Label { Text = title, AutoSize = true, Font = Bold, ForeColor = Ink, Margin = new Padding(0, 0, 0, S(4)) });
            foreach (var item in items) card.Controls.Add(item);
            card.Paint += (s, e) => { using (var pen = new Pen(Line)) e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1); };
            card.Resize += (s, e) => card.Invalidate();
            return card;
        }

        /// <summary>Sekme gövdesi: parçalar alt alta; fill olan parça kalan yüksekliği alır.</summary>
        public static TableLayoutPanel Page(Control fill, params Control[] items)
        {
            var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Back, Padding = new Padding(S(10), S(10), S(10), S(4)) };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (var item in items)
            {
                page.RowStyles.Add(item == fill ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
                page.Controls.Add(item);
            }
            if (fill == null) { page.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); page.Controls.Add(new Panel { Size = Size.Empty, Margin = Padding.Empty }); }
            return page;
        }

        public static void Grid(DataGridView grid, string emptyText)
        {
            grid.Dock = DockStyle.Fill;
            grid.Margin = new Padding(0, 0, 0, S(6));
            grid.BackgroundColor = Card_;
            grid.GridColor = Line;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.EnableHeadersVisualStyles = false;
            grid.AllowUserToResizeRows = false;
            var head = grid.ColumnHeadersDefaultCellStyle;
            head.BackColor = head.SelectionBackColor = Color.FromArgb(226, 232, 240);
            head.ForeColor = head.SelectionForeColor = Ink;
            head.Font = Bold;
            head.Padding = new Padding(S(4));
            var cell = grid.DefaultCellStyle;
            cell.BackColor = Card_; cell.ForeColor = Ink;
            cell.SelectionBackColor = Color.FromArgb(219, 234, 254); cell.SelectionForeColor = Ink;
            cell.Padding = new Padding(S(4), 0, S(4), 0);
            grid.Paint += (s, e) =>
            {
                if (grid.Rows.Count > 0) return;
                var area = new Rectangle(0, grid.ColumnHeadersHeight, grid.Width, grid.Height - grid.ColumnHeadersHeight);
                TextRenderer.DrawText(e.Graphics, emptyText, Text, area, Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            grid.Resize += (s, e) => grid.Invalidate();
        }
    }

    /// <summary>Düz sekme şeridi: seçili sekmenin altında renkli çizgi.</summary>
    public class FlatTabs : TabControl
    {
        public FlatTabs()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SizeMode = TabSizeMode.Fixed;
            ItemSize = new Size(Theme.S(110), Theme.S(34));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Back);
            using (var strip = new SolidBrush(Theme.Card_)) e.Graphics.FillRectangle(strip, 0, 0, Width, ItemSize.Height + 2);
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 0, ItemSize.Height + 2, Width, ItemSize.Height + 2);
            for (int i = 0; i < TabCount; i++)
            {
                var r = GetTabRect(i);
                bool on = i == SelectedIndex;
                TextRenderer.DrawText(e.Graphics, TabPages[i].Text, Theme.Bold, r, on ? Theme.Accent : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                if (on) using (var bar = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(bar, r.X + Theme.S(12), r.Bottom - Theme.S(3), r.Width - Theme.S(24), Theme.S(3));
            }
        }

        protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
    }
}
