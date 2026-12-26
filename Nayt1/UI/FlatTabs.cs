using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nayt1
{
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
