using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Nayt1
{
    public partial class Form1 : Form
    {
        const int WmHotkey = 0x312;

        readonly string folder = Application.StartupPath; // ayarlar exe ile birlikte başka PC'ye taşınır
        readonly string profilePath;
        Profile profile;

        readonly System.Windows.Forms.Timer monitor = new System.Windows.Forms.Timer { Interval = 200 }; // simge ~1 sn periyotla yanıp söner
        readonly FullBagDetector fullBag = new FullBagDetector();
        // Aynı kural: yeterince uzun süre kesintisiz. İki el ayrı izlenir: hangisi önce kırılırsa hammer'a o bastırır, sonra kırılan öteki el de yeniden bastırır.
        static readonly string[] Hands = { "sağ el", "sol el" };
        readonly FullBagDetector[] brokenHands = { new FullBagDetector(), new FullBagDetector() };
        readonly bool[] hammered = new bool[2];
        void ResetHands() { for (int i = 0; i < 2; i++) brokenHands[i].Reset(); }
        readonly StuckDetector stuckDetector = new StuckDetector();
        CheckBox unstuck;
        DateTime nextStuckLook;
        Point lastStuck;
        int rescues; // aynı yerde üst üste kaç kurtarma: her seferinde başka yönden ve daha uzağa
        readonly Indicator bagIndicator = Indicator.Bag();
        readonly Indicator durabilityIndicator = Indicator.Durability();
        bool watching, dumpedDurability;
        /// <summary>Ağırlık kontrolü aralığı: envanter her seferinde açılıp kapandığı için sık olmasın.</summary>
        const int WeightCheckSeconds = 120;
        DateTime nextWeightCheck = DateTime.UtcNow.AddSeconds(10);
        CheckBox moveOthers;
        CheckBox alwaysOnTop;
        CheckBox autoTrash;
        CheckBox genieControl;
        /// <summary>Her yer dolunca Town at.</summary>
        CheckBox town;
        /// <summary>Koddan eklenen alanları profildeki değerlere getirir (profil yüklenince).</summary>
        Action showProfile;
        double lastRight = -999, lastLeft = -999;

        CancellationTokenSource running;
        /// <summary>Çalışan görevin sekmesi ("VIP"/"ÖLÜM"): sekme durdur düğmesi yalnızca kendi sekmesinin görevini durdurur.</summary>
        string runningTab;
        /// <summary>Genel Durdur basılınca false: izleme, otomatik aktarım, skill/pot ve görevler yeniden "Oyunu bağla" denene kadar kapalı.</summary>
        bool connected = true;
        SkillPage skillPage;
        CapturePage capturePage;
        const string TabVip = "VIP", TabDeath = "ÖLÜM";

        /// <summary>Dolu çanta için iş başlatıldı: gösterge sönene ya da süre geçene kadar yeniden başlatılmaz.</summary>
        bool handled;
        DateTime handledAt;
        const int RetryMinutes = 10;

        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;

        /// <summary>Oyunu bağla beklemesi. Tek yer: buton yazısı, log ve zamanlayıcı bundan türer.</summary>
        const int ConnectDelayMs = 3000;
        static string ConnectSeconds { get { return (ConnectDelayMs / 1000.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); } }

        public Form1()
        {
            InitializeComponent();
            connect.Text = "Oyunu bağla (" + ConnectSeconds + " sn)";
            using (var stream = typeof(Form1).Assembly.GetManifestResourceStream("Nayt1.app.ico")) Icon = new Icon(stream); // pencere, görev çubuğu ve simge alanı
            InitializeTray();
            profilePath = Path.Combine(folder, "profile.json");
            profile = Profile.Load(profilePath);
            profile.Items = new List<Item>(); // liste her açılışta boş başlar; eşyalar taramayla dolar
            if (profile.Skills == null) profile.Skills = new List<TimedSkill>();
            skillPage = new SkillPage(profile, Save, Log, () => connected ? Game.Find(profile.ProcessName) : IntPtr.Zero, () => StopTab("Skill"));
            tabs.TabPages.Add(skillPage);
            capturePage = new CapturePage(() => profile.ProcessName, Log);
            tabs.TabPages.Add(capturePage);
            var stopVip = Theme.Style(new Button { Text = "Bu sekmeyi durdur" });
            stopVip.Click += (s, e) => StopTab(TabVip);
            var stopDeath = Theme.Style(new Button { Text = "Bu sekmeyi durdur" });
            stopDeath.Click += (s, e) => StopTab(TabDeath);
            moveOthers = new CheckBox
            {
                Text = "Listede olmayan eşyaları da taşı",
                AutoSize = true,
                Checked = profile.MoveOthers
            };
            moveOthers.CheckedChanged += (s, e) => { profile.MoveOthers = moveOthers.Checked; Save(); DevLog.Write("UI", "Listede olmayan eşyalar taşınsın: " + moveOthers.Checked); };
            autoTrash = new CheckBox { Text = "Çanta/ağırlık dolunca otomatik çöpe at", AutoSize = true, Checked = profile.AutoTrash };
            autoTrash.CheckedChanged += (s, e) => { profile.AutoTrash = autoTrash.Checked; Save(); DevLog.Write("UI", "Otomatik ağırlık/çöp kontrolü: " + autoTrash.Checked); };
            town = new CheckBox { Text = "Her yer tamamen dolunca Town at", AutoSize = true, Checked = profile.TownWhenFull };
            town.CheckedChanged += (s, e) => { profile.TownWhenFull = town.Checked; Save(); DevLog.Write("UI", "Dolunca Town: " + town.Checked); };
            var geniePoint = GenieOptions();
            var rescue = UnstuckOptions();
            var huntPoint = CoordinateRow("Ölüm noktası", TabDeath, () => new Point(profile.DeathX, profile.DeathY), p => { profile.DeathX = p.X; profile.DeathY = p.Y; });
            WireGrid();
            ShowItems();

            dryRun.Checked = profile.DryRun;
            dryRun.CheckedChanged += (s, e) => { profile.DryRun = dryRun.Checked; Save(); };
            auto.CheckedChanged += (s, e) => { fullBag.Reset(); handled = false; };
            hammer.Checked = profile.Hammer;
            hammerKey.SelectedItem = profile.HammerKey;
            hammerPage.SelectedItem = profile.HammerPage;
            hammerPage.SelectedIndexChanged += (s, e) => { profile.HammerPage = (string)hammerPage.SelectedItem; Save(); };
            hammer.CheckedChanged += (s, e) => { profile.Hammer = hammer.Checked; ResetHands(); hammered[0] = hammered[1] = false; Save(); };
            hammerKey.SelectedIndexChanged += (s, e) => { profile.HammerKey = (string)hammerKey.SelectedItem; Save(); };
            currentLevel.ValueChanged += (s, e) =>
            {
                // Kullanıcı elle girdiyse (ekrandan okunan değer atanırken değil) bu değer geçerlidir; ekrandan okuma onu ezmez.
                if (!settingLevel) { levelFromUser = true; DevLog.Write("UI", "Seviye elle girildi: " + currentLevel.Value + " (ekrandan okunan değer bunu değiştirmeyecek)"); }
                startDeath.Enabled = false;
                // Ölerek seviye atlanamaz: hedef seviye şu anki seviyeyi aşamaz.
                targetLevel.Maximum = currentLevel.Value;
            };
            targetLevel.ValueChanged += (s, e) => startDeath.Enabled = false;
            targetExp.ValueChanged += (s, e) => startDeath.Enabled = false;
            premium.SelectedIndexChanged += (s, e) => startDeath.Enabled = false;
            premium.SelectedIndex = 1;
            calculate.Click += Calculate;
            startDeath.Click += StartDeath;
            connect.Click += Connect;
            scan.Click += (s, e) =>
            {
                if (running != null) { Log("Başka bir görev çalışıyor."); return; }
                // Her tarama sıfırdan: önce liste tamamen boşaltılır (önceki etiket/seçimler taşınmaz).
                profile.Items = new List<Item>();
                Save();
                ShowItems();
                DevLog.Write("Liste", "Tarama başlıyor: liste boşaltıldı.");
                Start("Tarama", game =>
                {
                    var found = new StoreTask(game, profile, Log).Scan();
                    BeginInvoke((Action)(() => { ApplyScan(found); Activate(); }));
                }, TabVip);
            };
            transfer.Click += (s, e) => Start("Aktarım", game => Transfer(game, new StoreTask(game, profile, Log) { TrashAll = true }), TabVip);
            stop.Click += (s, e) => Stop("Durduruldu.");
            monitor.Tick += Watch;
            monitor.Start();

            // Profil yedekleme / yükleme butonları
            var btnExport = Theme.Style(new Button { Text = "Profil yedekle" });
            btnExport.Click += BtnExportProfile_Click;

            var btnImport = Theme.Style(new Button { Text = "Profil yükle" });
            btnImport.Click += BtnImportProfile_Click;

            // Her zaman üstte: oyunun üstünde kalır (Alt+Tab gerekmez). Pencere öne geçse de odağı oyun alır; girdi için
            // oyunun ön planda olması yine gerekir, bu yüzden Start oyunu öne getirir.
            alwaysOnTop = new CheckBox
            {
                Text = "Her zaman üstte",
                AutoSize = true,
                Checked = profile.AlwaysOnTop
            };
            TopMost = alwaysOnTop.Checked;
            alwaysOnTop.CheckedChanged += (s, e) =>
            {
                TopMost = alwaysOnTop.Checked;
                profile.AlwaysOnTop = alwaysOnTop.Checked;
                Save();
                DevLog.Write("UI", "Her zaman üstte: " + alwaysOnTop.Checked);
            };
            BuildLayout(stopVip, stopDeath, btnExport, btnImport, geniePoint, rescue, huntPoint, GateOptions());
        }

        /// <summary>Simge durumundaki/gizli pencereyi eski konumuna getirir ve öne alır.</summary>
        void RestoreWindow()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; // RestoreBounds ile eski yerine döner
            Activate();
        }

        private void InitializeTray()
        {
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("Göster", null, (s, e) => RestoreWindow());
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Çıkış", null, (s, e) => Application.Exit());

            trayIcon = new NotifyIcon
            {
                Icon = this.Icon ?? System.Drawing.SystemIcons.Application,
                Visible = false,
                ContextMenuStrip = trayMenu,
                Text = "Nayt1 - Çalışıyor"
            };
            trayIcon.DoubleClick += (s, e) => RestoreWindow();
            trayIcon.Visible = true;
        }

        private void Save()
        {
            profile.Save(profilePath);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RegisterHotKey(Handle, 1, 0x2 | 0x4, (uint)Keys.Q);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Stop("Uygulama kapanıyor.");
            UnregisterHotKey(Handle, 1);
            trayIcon.Visible = false;
            trayIcon.Dispose();
            trayMenu.Dispose();
            base.OnFormClosing(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotkey) Stop("Durduruldu.");
            base.WndProc(ref m);
        }

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }
}
