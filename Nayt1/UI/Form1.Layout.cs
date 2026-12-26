using System.Drawing;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>Pencere düzeni: kontroller Form1/Designer'da oluşturulur, yerleri yalnızca burada belirlenir.</summary>
    public partial class Form1
    {
        readonly ToolTip tips = new ToolTip { AutoPopDelay = 20000 };

        void BuildLayout(Control stopVip, Control stopDeath, Control export, Control import, Control geniePoint, Control rescue, Control huntPoint, Control gate)
        {
            SuspendLayout();
            BackColor = Theme.Back;
            ForeColor = Theme.Ink;

            // Üst şerit: bağlan / durdur, durum, her zaman üstte
            Theme.Style(connect, Theme.Accent);
            Theme.Style(stop, Theme.Danger);
            alwaysOnTop.ForeColor = Color.White;
            alwaysOnTop.Dock = DockStyle.None;
            var top = Theme.Toolbar(alwaysOnTop, connect, stop);
            top.Margin = Padding.Empty;
            status.Dock = DockStyle.Fill;
            status.AutoSize = false;
            status.AutoEllipsis = true;
            status.Height = Theme.S(22);
            status.Margin = Padding.Empty;
            status.ForeColor = Color.FromArgb(203, 213, 225);
            var header = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, BackColor = Theme.Header, Padding = new Padding(Theme.S(12), Theme.S(8), Theme.S(12), Theme.S(4)) };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.Controls.Add(top);
            header.Controls.Add(status);

            // VIP KEY
            Theme.Style(scan);
            Theme.Style(transfer, Theme.Accent);
            var options = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
            options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            foreach (var box in new[] { auto, moveOthers, autoTrash, town, dryRun })
            {
                box.Margin = new Padding(0, Theme.S(3), 0, Theme.S(3));
                options.Controls.Add(box);
            }
            genieControl.Margin = new Padding(0, Theme.S(3), 0, Theme.S(3));
            Theme.Grid(grid, "Liste boş. Eşyaları görmek için \"Çantayı tara\"ya basın.");
            choiceColumn.FlatStyle = FlatStyle.Flat;
            vipPage.Controls.Add(Theme.Page(grid,
                Theme.Toolbar(stopVip, scan, transfer),
                Theme.Card("Otomatik işler", options),
                Theme.Card("Genie", genieControl, geniePoint, rescue),
                grid,
                Theme.Row(export, import)));

            // ÖLÜM
            Theme.Style(calculate);
            Theme.Style(startDeath, Theme.Danger);
            deathPlan.MaximumSize = new Size(Theme.S(620), 0);
            deathPlan.Margin = new Padding(0, Theme.S(4), 0, Theme.S(4));
            deathPage.Controls.Add(Theme.Page(null,
                Theme.Toolbar(stopDeath, calculate, startDeath),
                Theme.Card("Seviye ve hedef",
                    Theme.Row(Theme.Caption("Şu anki seviye"), currentLevel, Theme.Caption("Hedef seviye"), targetLevel, Theme.Caption("Hedef EXP %"), targetExp),
                    Theme.Row(Theme.Caption("Premium"), premium)),
                Theme.Card("Doğunca koşulacak yer", huntPoint, gate, Theme.Note("Doğunca önce buraya koşar, canavarı burada arar. Sıfırsa yürümez, doğduğu yerde canavar bekler.")),
                Theme.Card("Plan", deathPlan)));

            // Skill / Pot: hammer da bir tuş basımı olduğu için burada
            skillPage.AddCard(Theme.Card("Silah tamiri", Theme.Row(hammer, Theme.Caption("Sayfa"), hammerPage, Theme.Caption("Tuş"), hammerKey)));

            // Günlük
            logList.BorderStyle = BorderStyle.None;
            logList.Dock = DockStyle.Fill;
            logList.IntegralHeight = false;
            logList.ForeColor = Theme.Ink;
            logList.HorizontalScrollbar = true;
            var log = new Panel { Dock = DockStyle.Bottom, Height = Theme.S(140), BackColor = Theme.Card_, Padding = new Padding(Theme.S(12), Theme.S(6), Theme.S(4), Theme.S(4)) };
            log.Controls.Add(logList);
            log.Controls.Add(new Label { Text = "Günlük", Dock = DockStyle.Top, Height = Theme.S(20), Font = Theme.Bold });
            log.Paint += (s, e) => { using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 0, 0, log.Width, 0); };

            foreach (TabPage page in tabs.TabPages) { page.UseVisualStyleBackColor = false; page.BackColor = Theme.Back; }
            Controls.Add(tabs);
            Controls.Add(header);
            Controls.Add(log);
            MinimumSize = new Size(Theme.S(700), Theme.S(640));

            tips.SetToolTip(moveOthers, "Önce VIP'e, yer yoksa Magic Bag'e taşır. 'Üstümde kalsın' seçilenler kalır.");
            tips.SetToolTip(autoTrash, "Çanta ya da ağırlık dolunca 'Çöpe at' seçilenleri atar. " + (WeightCheckSeconds / 60.0).ToString("0.##") + " dakikada bir envanteri açıp bakar.");
            tips.SetToolTip(town, "Çanta, VIP ve Magic Bag'lerin hepsi tamamen doluysa Town'a gider.");
            tips.SetToolTip(genieControl, "Genie durmaz: Attack mode Off yapılır, aktarım biter, yeniden On yapılır.");
            tips.SetToolTip(unstuck, "Genie açıkken konum ve EXP bu süre boyunca değişmezse: Attack Off, geri çekilip açık yöne yürür, Attack On.");
            ResumeLayout(true);
        }
    }
}
