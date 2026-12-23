using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>
    /// "Skill / Pot" sekmesi. Her satır bir tuş: skill barındaki rakama basılır. Ne zaman basılacağı:
    ///  - "Süre": bekleme süresi dolunca (örn. rogue Light Feet).
    ///  - "HP altında" / "MP altında": karakterin HP/MP yüzdesi eşiğin altına inince (HP/MP pot ya da heal skili).
    /// Her satırın "Bekleme" süresi, basıştan sonra aynı tuşa tekrar basmadan önce beklenecek en az süredir (pot/skill yeniden kullanım süresi).
    /// Yalnızca oyun öndeyken basılır.
    /// </summary>
    public class SkillPage : TabPage
    {
        const int Rows = 8;
        public const string ByTime = "Süre", ByHp = "HP altında", ByMp = "MP altında";
        readonly Profile profile;
        readonly Action save;
        readonly Action<string> log;
        readonly Func<IntPtr> findGame;
        readonly CheckBox master = new CheckBox { Text = "Skill / pot kullanımını çalıştır", AutoSize = true, Location = new Point(10, 10) };
        readonly Label status = new Label { AutoSize = true, Location = new Point(270, 12), Text = "Kapalı." };
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 300 };
        readonly List<Row> rows = new List<Row>();
        readonly DateTime[] lastPressed = new DateTime[Rows];
        int busy;

        class Row { public CheckBox On; public TextBox Name; public ComboBox Trigger, Page, Key; public NumericUpDown Percent, Cooldown; }

        public SkillPage(Profile profile, Action save, Action<string> log, Func<IntPtr> findGame, Action stopTab)
        {
            Text = "Skill / Pot";
            AutoScroll = true;
            this.profile = profile; this.save = save; this.log = log; this.findGame = findGame;
            Defaults();

            int[] x = { 10, 50, 170, 280, 340, 400, 470 };
            string[] heads = { "Açık", "Ad", "Ne zaman basılsın", "Eşik %", "Sayfa (F)", "Tuş", "Bekleme (sn)" };
            Controls.Add(master); Controls.Add(status);
            var stopButton = new Button { Text = "Bu sekmeyi durdur", AutoSize = true, Location = new Point(500, 6) };
            stopButton.Click += (a, b) => stopTab();
            Controls.Add(stopButton);
            for (int c = 0; c < heads.Length; c++)
                Controls.Add(new Label { Text = heads[c], AutoSize = true, Location = new Point(x[c], 42), Font = new Font(Font, FontStyle.Bold) });

            for (int i = 0; i < Rows; i++)
            {
                var s = profile.Skills[i];
                int y = 66 + i * 30;
                var r = new Row
                {
                    On = new CheckBox { Checked = s.Enabled, AutoSize = true, Location = new Point(x[0] + 6, y + 3) },
                    Name = new TextBox { Text = s.Name, Width = 112, Location = new Point(x[1], y) },
                    Trigger = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100, Location = new Point(x[2], y) },
                    Percent = new NumericUpDown { Minimum = 1, Maximum = 99, Width = 50, Location = new Point(x[3], y) },
                    Page = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 55, Location = new Point(x[4], y) },
                    Key = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 45, Location = new Point(x[5], y) },
                    Cooldown = new NumericUpDown { Minimum = 1, Maximum = 3600, DecimalPlaces = 1, Width = 70, Location = new Point(x[6], y) }
                };
                r.Trigger.Items.AddRange(new object[] { ByTime, ByHp, ByMp });
                r.Page.Items.AddRange(new object[] { "-", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8" });
                r.Key.Items.AddRange(new object[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" });
                r.Trigger.SelectedItem = s.Trigger ?? ByTime;
                r.Percent.Value = Math.Max(1, Math.Min(99, s.Percent));
                r.Page.SelectedItem = string.IsNullOrEmpty(s.Page) ? "-" : s.Page;
                r.Key.SelectedItem = s.Key ?? "1";
                r.Cooldown.Value = (decimal)Math.Max(1, Math.Min(3600, s.CooldownSeconds));
                r.Percent.Enabled = (s.Trigger ?? ByTime) != ByTime;
                int index = i;
                EventHandler changed = (a, b) => { r.Percent.Enabled = (string)r.Trigger.SelectedItem != ByTime; Read(index, r); save(); };
                r.On.CheckedChanged += changed; r.Name.TextChanged += changed; r.Trigger.SelectedIndexChanged += changed; r.Percent.ValueChanged += changed;
                r.Page.SelectedIndexChanged += changed; r.Key.SelectedIndexChanged += changed; r.Cooldown.ValueChanged += changed;
                rows.Add(r);
                Controls.AddRange(new Control[] { r.On, r.Name, r.Trigger, r.Percent, r.Page, r.Key, r.Cooldown });
            }

            Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(600, 0), Location = new Point(10, 66 + Rows * 30 + 8),
                Text = "Ne zaman: 'Süre' = bekleme dolunca basar (Light Feet gibi). 'HP altında' / 'MP altında' = HP ya da MP yüzdesi eşiğin altına inince basar "
                     + "(HP pot, MP pot, heal skili).\r\nBekleme: bastıktan sonra aynı tuşa tekrar basmadan önce beklenecek süre; potun/skillin yeniden kullanım süresini yazın.\r\n"
                     + "Skill barı sayfası: skilli F tuşuyla başka sayfaya koyduysanız o sayfa, yoksa '-'. Yalnızca oyun öndeyken basılır."
            });

            master.CheckedChanged += (a, b) =>
            {
                Array.Clear(lastPressed, 0, lastPressed.Length);
                status.Text = master.Checked ? "Çalışıyor." : "Kapalı.";
                DevLog.Write("Skill", "Skill/pot " + (master.Checked ? "AÇILDI" : "KAPANDI") + ": "
                    + string.Join(", ", profile.Skills.Where(k => k.Enabled).Select(k => k.Name + " [" + k.Trigger + (k.Trigger == ByTime ? "" : " %" + k.Percent) + "] " + k.Page + " " + k.Key + " /" + k.CooldownSeconds + " sn")));
            };
            timer.Tick += Tick;
            timer.Start();
        }

        /// <summary>Eksik satırları doldurur; yeni (boş) profilde pot/heal/hız önerileriyle başlar (hepsi kapalı).</summary>
        void Defaults()
        {
            if (profile.Skills == null) profile.Skills = new List<TimedSkill>();
            var presets = new[]
            {
                new TimedSkill { Name = "HP pot", Trigger = ByHp, Percent = 50, Key = "1", CooldownSeconds = 3 },
                new TimedSkill { Name = "MP pot", Trigger = ByMp, Percent = 30, Key = "2", CooldownSeconds = 3 },
                new TimedSkill { Name = "Heal", Trigger = ByHp, Percent = 60, Key = "3", CooldownSeconds = 5 },
                new TimedSkill { Name = "Light Feet", Trigger = ByTime, Percent = 50, Key = "4", CooldownSeconds = 60 },
            };
            while (profile.Skills.Count < Rows)
            {
                int n = profile.Skills.Count;
                profile.Skills.Add(n < presets.Length ? presets[n] : new TimedSkill { Name = "", Trigger = ByTime, Percent = 50, Key = "5", CooldownSeconds = 30 });
            }
            foreach (var s in profile.Skills) { if (string.IsNullOrEmpty(s.Trigger)) s.Trigger = ByTime; if (s.Percent < 1) s.Percent = 50; }
        }

        /// <summary>Skill/pot kullanımını kapatır (ayarlar korunur).</summary>
        public void Stop() { master.Checked = false; }

        void Read(int index, Row r)
        {
            var s = profile.Skills[index];
            s.Enabled = r.On.Checked; s.Name = r.Name.Text; s.Key = (string)r.Key.SelectedItem; s.Trigger = (string)r.Trigger.SelectedItem;
            s.Percent = (int)r.Percent.Value;
            s.Page = (string)r.Page.SelectedItem == "-" ? "" : (string)r.Page.SelectedItem;
            s.CooldownSeconds = (double)r.Cooldown.Value;
        }

        void Tick(object sender, EventArgs e)
        {
            if (!master.Checked || Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
            try
            {
                var window = findGame();
                if (window == IntPtr.Zero || Game.Foreground != window) { status.Text = "Oyun öne gelince basılır."; return; }
                var game = new Game(window, CancellationToken.None);

                double? hp = null, mp = null;
                if (profile.Skills.Any(k => k.Enabled && k.Trigger != ByTime))
                    using (var frame = game.Capture()) Hud.Vitals(frame, out hp, out mp);
                status.Text = "Çalışıyor." + (hp.HasValue || mp.HasValue ? "  HP %" + (hp.HasValue ? (hp.Value * 100).ToString("0") : "?") + "  MP %" + (mp.HasValue ? (mp.Value * 100).ToString("0") : "?") : "");

                var now = DateTime.UtcNow;
                for (int i = 0; i < Rows; i++)
                {
                    var s = profile.Skills[i];
                    if (!s.Enabled || string.IsNullOrEmpty(s.Key)) continue;
                    if (lastPressed[i] != default(DateTime) && (now - lastPressed[i]).TotalSeconds < s.CooldownSeconds) continue;
                    string why;
                    if (s.Trigger == ByHp) { if (!hp.HasValue || hp.Value * 100 >= s.Percent) continue; why = "HP %" + (hp.Value * 100).ToString("0") + " < " + s.Percent; }
                    else if (s.Trigger == ByMp) { if (!mp.HasValue || mp.Value * 100 >= s.Percent) continue; why = "MP %" + (mp.Value * 100).ToString("0") + " < " + s.Percent; }
                    else why = "bekleme doldu";

                    if (!string.IsNullOrEmpty(s.Page)) { game.Press((Keys)Enum.Parse(typeof(Keys), s.Page)); Thread.Sleep(120); }
                    game.Press((Keys)Enum.Parse(typeof(Keys), "D" + s.Key));
                    lastPressed[i] = now;
                    log("Basıldı: " + s.Name + " (" + (string.IsNullOrEmpty(s.Page) ? "" : s.Page + " ") + s.Key + "), neden: " + why + ", en erken " + s.CooldownSeconds + " sn sonra tekrar.");
                    return; // bir tick'te tek tuş
                }
            }
            catch (InvalidOperationException ex) { status.Text = ex.Message; }
            catch (Exception ex) { status.Text = "Hata: " + ex.Message; DevLog.Error("Skill", ex); }
            finally { Interlocked.Exchange(ref busy, 0); }
        }
    }
}
