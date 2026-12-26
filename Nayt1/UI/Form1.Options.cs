using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>Koddan kurulan ayar satırları: Genie, takılma, Gate, koordinat.</summary>
    public partial class Form1
    {
        /// <summary>VIP KEY sekmesindeki Genie ayarları: Attack kapat/aç kutusunu kurar, aktarım noktası satırını döndürür.</summary>
        Control GenieOptions()
        {
            genieControl = new CheckBox { Text = "Aktarımda Genie Attack'ı kapat, bitince aç", AutoSize = true, Checked = profile.GenieControl };
            genieControl.CheckedChanged += (s, e) => { profile.GenieControl = genieControl.Checked; Save(); DevLog.Write("UI", "Aktarımda Genie Attack kapat/aç: " + genieControl.Checked); };
            showProfile += () => genieControl.Checked = profile.GenieControl;
            return CoordinateRow("Aktarım noktası", TabVip, () => new Point(profile.GenieX, profile.GenieY), p => { profile.GenieX = p.X; profile.GenieY = p.Y; });
        }

        /// <summary>Genie takılırsa kurtarma seçeneği ve süresi.</summary>
        Control UnstuckOptions()
        {
            unstuck = new CheckBox { Text = "Genie takılırsa kurtar", AutoSize = true, Checked = profile.UnstuckGenie };
            unstuck.CheckedChanged += (s, e) => { profile.UnstuckGenie = unstuck.Checked; stuckDetector.Reset(); Save(); DevLog.Write("UI", "Genie takılırsa kurtar: " + unstuck.Checked); };
            Func<int, decimal> limit = v => Math.Max(10, Math.Min(600, v));
            var seconds = new NumericUpDown { Minimum = 10, Maximum = 600, Width = Theme.S(55), Value = limit(profile.UnstuckSeconds) };
            seconds.ValueChanged += (s, e) => { profile.UnstuckSeconds = (int)seconds.Value; Save(); };
            showProfile += () => { unstuck.Checked = profile.UnstuckGenie; seconds.Value = limit(profile.UnstuckSeconds); };
            return Theme.Row(unstuck, Theme.Caption("Yerinde kalma süresi (sn)"), seconds);
        }

        /// <summary>Haritadan nokta seçme satırı (X, Y, "Şu anki konumu al"): Genie aktarımı ve ölüm döngüsü ortak kullanır. 0 = belirlenmemiş.</summary>
        Control CoordinateRow(string caption, string tab, Func<Point> get, Action<Point> set)
        {
            Func<int, decimal> limit = v => Math.Max(0, Math.Min(9999, v));
            var x = new NumericUpDown { Minimum = 0, Maximum = 9999, Width = Theme.S(60), Value = limit(get().X) };
            var y = new NumericUpDown { Minimum = 0, Maximum = 9999, Width = Theme.S(60), Value = limit(get().Y) };
            var here = Theme.Style(new Button { Text = "Şu anki konumu al" });
            bool showing = false; // iki kutu birlikte doldurulurken yarım değer kaydedilmesin
            EventHandler changed = (s, e) => { if (showing) return; set(new Point((int)x.Value, (int)y.Value)); Save(); };
            x.ValueChanged += changed;
            y.ValueChanged += changed;
            Action<Point> show = p => { showing = true; x.Value = limit(p.X); y.Value = limit(p.Y); showing = false; };
            showProfile += () => show(get());
            here.Click += (s, e) => Start("Konum okuma", game =>
            {
                var p = new Walker(game, Log).Position();
                if (p == null) { Log("Konum okunamadı; koordinatları elle girin."); return; }
                BeginInvoke((Action)(() => { show(p.Value); changed(null, null); Log(caption + ": " + p.Value.X + ", " + p.Value.Y); }));
            }, tab);
            var reset = Theme.Style(new Button { Text = "Sıfırla" });
            reset.Click += (s, e) => { show(Point.Empty); changed(null, null); Log(caption + " sıfırlandı: karakter yürütülmeyecek."); };
            return Theme.Row(Theme.Caption(caption), Theme.Caption("X"), x, Theme.Caption("Y"), y, here, reset, Theme.Caption("0 = yürüme"));
        }

        /// <summary>Ölüm döngüsünde sıkışınca Gate seçeneği.</summary>
        Control GateOptions()
        {
            var on = new CheckBox { Text = "Takılınca Gate skilli at", AutoSize = true, Checked = profile.DeathGate };
            var page = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Theme.S(50) };
            var key = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Theme.S(45) };
            page.Items.AddRange(new object[] { "-", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8" });
            key.Items.AddRange(new object[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" });
            Action show = () => { on.Checked = profile.DeathGate; page.SelectedItem = profile.GatePage ?? "-"; key.SelectedItem = profile.GateKey ?? "0"; };
            show();
            on.CheckedChanged += (s, e) => { profile.DeathGate = on.Checked; Save(); DevLog.Write("UI", "Takılınca Gate: " + on.Checked); };
            page.SelectedIndexChanged += (s, e) => { profile.GatePage = (string)page.SelectedItem; Save(); };
            key.SelectedIndexChanged += (s, e) => { profile.GateKey = (string)key.SelectedItem; Save(); };
            showProfile += show;
            tips.SetToolTip(on, "Karakter yürürken aynı yerde sıkışırsa Gate ile doğma noktasına ışınlanır, oradan yeniden yürür. Skill barında Gate olmalı.");
            return Theme.Row(on, Theme.Caption("Sayfa"), page, Theme.Caption("Tuş"), key);
        }
    }
}
