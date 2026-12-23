using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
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
        readonly FullBagDetector brokenWeapon = new FullBagDetector(); // aynı kural: yeterince uzun süre kesintisiz
        readonly Indicator bagIndicator = Indicator.Bag();
        readonly Indicator durabilityIndicator = Indicator.Durability();
        bool watching, hammered;

        CancellationTokenSource running;

        bool handled;

        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;

        /// <summary>Oyunu bağla beklemesi. Tek yer: buton yazısı, log ve zamanlayıcı bundan türer.</summary>
        const int ConnectDelayMs = 3000;
        static string ConnectSeconds { get { return (ConnectDelayMs / 1000.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); } }

        public Form1()
        {
            InitializeComponent();
            connect.Text = "Oyunu bağla (" + ConnectSeconds + " sn)";
            InitializeTray();
            profilePath = Path.Combine(folder, "profile.json");
            profile = Profile.Load(profilePath);
            profile.Items = new List<Item>(); // liste her açılışta boş başlar; eşyalar taramayla dolar
            tabs.TabPages.Add(new CapturePage(() => profile.ProcessName, Log));
            WireGrid();
            ShowItems();

            dryRun.Checked = profile.DryRun;
            dryRun.CheckedChanged += (s, e) => { profile.DryRun = dryRun.Checked; Save(); };
            auto.CheckedChanged += (s, e) => { fullBag.Reset(); handled = false; };
            hammer.Checked = profile.Hammer;
            hammerKey.SelectedItem = profile.HammerKey;
            hammerPage.SelectedItem = profile.HammerPage;
            hammerPage.SelectedIndexChanged += (s, e) => { profile.HammerPage = (string)hammerPage.SelectedItem; Save(); };
            hammer.CheckedChanged += (s, e) => { profile.Hammer = hammer.Checked; brokenWeapon.Reset(); hammered = false; Save(); };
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
            test.Click += (s, e) =>
            {
                // Çalışan görev varsa düğme durdurur; yoksa envanter tuşunu gönderir (Start: oyun bulma, öne getirme, hata yakalama ortak).
                if (running != null) { Stop("Durduruldu."); return; }
                Keys key = profile.InventoryKeyOrDefault();
                Start("Tuş denemesi", game =>
                {
                    game.Press(key);
                    game.Wait(500); // envanterin açılması için
                    Log("Test tuşu gönderildi (" + key + "). Oyunda inventory açılması bekleniyor.");
                });
            };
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
                });
            };
            transfer.Click += (s, e) => Start("Aktarım", game => new StoreTask(game, profile, Log).Run());
            stop.Click += (s, e) => Stop("Durduruldu.");
            monitor.Tick += Watch;
            monitor.Start();

            // Profil yedekleme / yükleme butonları (konumu tasarımcı üzerinden değiştirilebilir)
            var btnExport = new Button
            {
                Text = "Profil Yedekle",
                Location = new Point(10, 460),
                Size = new Size(100, 30)
            };
            btnExport.Click += BtnExportProfile_Click;
            Controls.Add(btnExport);

            var btnImport = new Button
            {
                Text = "Profil Yükle",
                Location = new Point(120, 460),
                Size = new Size(100, 30)
            };
            btnImport.Click += BtnImportProfile_Click;
            Controls.Add(btnImport);

            // Her zaman üstte: oyunun üstünde kalır (Alt+Tab gerekmez). Pencere öne geçse de odağı oyun alır; girdi için
            // oyunun ön planda olması yine gerekir, bu yüzden Start oyunu öne getirir.
            var alwaysOnTop = new CheckBox
            {
                Text = "Her zaman üstte",
                Location = new Point(235, 466),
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
            Controls.Add(alwaysOnTop);
        }

        void WireGrid()
        {
            // Seçenekler tek yerde (ItemChoice). "Sadece Magic Bag'e al": ipucunda "Cannot be traded, sold or stored"
            // yazan eşyalar warehouse'a girmez; kullanıcı bunu kendisi seçer. Tarama bilgiyi "Not" sütununa yazar.
            choiceColumn.Items.Clear();
            choiceColumn.Items.AddRange(ItemChoice.All);
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "noteColumn", HeaderText = "Not", ReadOnly = true, FillWeight = 30F });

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
                DevLog.Write("Liste", "Eşya güncellendi: etiket='" + item.Label + "' seçim='" + ItemChoice.Of(item) + "' depolanamaz(ipucu)=" + item.CannotStore);
                Save();
            };
        }

        Progress Target { get { return new Progress { Level = (int)targetLevel.Value, Exp = (double)targetExp.Value }; } }

        double Loss { get { return new[] { 5, 2.5, 1 }[premium.SelectedIndex]; } }

        bool settingLevel, levelFromUser;

        /// <summary>Seviyeyi programatik atar (kullanıcı girişi sayılmaz).</summary>
        void SetLevel(int level)
        {
            settingLevel = true;
            try { currentLevel.Value = level; } finally { settingLevel = false; }
        }

        void Calculate(object sender, EventArgs e)
        {
            var target = Target;
            int level = (int)currentLevel.Value;
            bool userLevel = levelFromUser;
            double loss = Loss;
            Start("Hesaplama", game =>
            {
                var task = NewDeathTask(game, target, loss, userLevel ? level : (int?)null);
                int? read = task.ReadLevel();
                if (userLevel && read.HasValue && read.Value != level)
                    DevLog.Write("UI", "Ekrandan okunan seviye (" + read.Value + ") ile elle girilen (" + level + ") farklı; elle girilen kullanılıyor.");
                var now = new Progress { Level = userLevel ? level : read ?? level, Exp = task.ReadExp() };
                int deaths = Progress.Deaths(now, target, loss);
                if (target.Level > now.Level || target.Total >= now.Total)
                {
                    BeginInvoke((Action)(() =>
                    {
                        SetLevel(now.Level);
                        deathPlan.Text = "Şu an " + now + "; hedef " + target + " bundan yüksek ya da aynı: ölerek yükselinemez, hesap yapılmadı.";
                        startDeath.Enabled = false;
                        Log(deathPlan.Text);
                        Activate();
                    }));
                    return;
                }
                BeginInvoke((Action)(() =>
                {
                    SetLevel(now.Level);
                    deathPlan.Text = "Şu an " + now + " → hedef " + target + ": " + deaths + " ölüm (hedefin altına inmez)" + (deaths == 0 ? "; bir ölüm bile hedefin altına düşürür." : "");
                    startDeath.Enabled = deaths > 0;
                    Log(deathPlan.Text);
                    Activate();
                }));
            });
        }

        DeathTask NewDeathTask(Game game, Progress target, double loss, int? knownLevel = null)
        {
            return new DeathTask(game, target, loss, Log, knownLevel);
        }

        void StartDeath(object sender, EventArgs e)
        {
            var target = Target;
            double loss = Loss;
            int? knownLevel = levelFromUser ? (int)currentLevel.Value : (int?)null;
            var answer = MessageBox.Show(this,
                deathPlan.Text + "\n\nKaybedilen EXP geri alınamaz.\nGenie ve otomatik pot kapalı, doğma noktası Raon Camp olmalı.\n\nBaşlansın mı?",
                "Ölüm döngüsü", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.OK) return;
            startDeath.Enabled = false;
            Start("Ölüm döngüsü", game => NewDeathTask(game, target, loss, knownLevel).Run());
        }

        void ShowItems()
        {
            grid.Rows.Clear();
            foreach (var item in profile.Items)
            {
                int i = grid.Rows.Add(Vision.FromBase64(item.Icon), item.Label, ItemChoice.Of(item), item.CannotStore ? "Depolanamaz: yalnızca Magic Bag" : "");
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
            int fresh = 0, restricted = 0;
            foreach (var scanned in found)
            {
                Item item = previous.FirstOrDefault(x => !rebuilt.Contains(x) && Vision.SameItem(Vision.FromBase64(x.Icon), scanned.Icon));
                if (item == null)
                {
                    item = new Item { Icon = Vision.ToBase64(scanned.Icon), Label = "yeni" };
                    fresh++;
                }
                item.CannotStore = scanned.CannotStore; // eskiyse zaten profildeki kural; yeniyse ipucundan okunan
                if (item.CannotStore) restricted++;
                rebuilt.Add(item);
            }
            int dropped = previous.Count(p => !rebuilt.Contains(p));
            profile.Items = rebuilt;
            Save();
            ShowItems();
            DevLog.Write("Liste", "Liste baştan kuruldu: " + rebuilt.Count + " eşya (" + fresh + " yeni, " + dropped + " çantadan çıktığı için listeden düştü).");
            Log(found.Count + " farklı eşya listelendi: " + fresh + " yeni, " + (found.Count - fresh) + " önceden bilinen" + (dropped > 0 ? ", " + dropped + " eşya çantada olmadığı için listeden çıktı" : "")
                + (restricted > 0 ? "; " + restricted + " tanesi 'depolanamaz' (yalnızca Magic Bag)." : "."));
        }

        /// <summary>Bağlanınca oyundan seviyeyi okur; şu anki ve hedef seviyeyi aynı değere ayarlar (ölerek seviye çıkılamaz).</summary>
        void ReadCurrentLevel()
        {
            // Loss/Target kontrollerden okunur: arka plan iş parçacığında değil, burada (arayüz iş parçacığında) alınmalı.
            var levelTarget = Target; double levelLoss = Loss;
            Start("Seviye okuma", game =>
            {
                var task = NewDeathTask(game, levelTarget, levelLoss);
                int? level = task.ReadLevel();
                if (level == null) { Log("Oyundan seviye okunamadı; seviyeyi elle girin."); return; }
                BeginInvoke((Action)(() =>
                {
                    if (levelFromUser) { DevLog.Write("Ölüm", "Ekrandan okunan seviye=" + level.Value + ", ama seviye elle girilmiş: değiştirilmedi."); return; }
                    SetLevel(level.Value);
                    targetLevel.Value = level.Value;
                    DevLog.Write("Ölüm", "Bağlanınca okunan seviye=" + level.Value + ": şu anki ve hedef seviye buna ayarlandı.");
                    Log("Oyundaki seviye: " + level.Value + " (şu anki ve hedef seviye buna ayarlandı).");
                }));
            });
        }

        void Connect(object sender, EventArgs e)
        {
            Log(ConnectSeconds + " saniye içinde oyun penceresine geçin.");
            var timer = new System.Windows.Forms.Timer { Interval = ConnectDelayMs };
            timer.Tick += (s, a) =>
            {
                timer.Dispose();
                var window = Game.Foreground;
                if (window == Handle) { Log("Oyun penceresine geçilmedi."); return; }
                profile.ProcessName = Game.ProcessNameOf(window);
                Save();
                Log("Bağlandı: " + profile.ProcessName);
                ReadCurrentLevel();
            };
            timer.Start();
        }

        /// <summary>
        /// Starts a game task. This is the legacy method - new tasks should use the task manager.
        /// </summary>
        /// <param name="name">Task name.</param>
        /// <param name="work">The work to execute.</param>
        async void Start(string name, Action<Game> work)
        {
            if (running != null) { Log("Başka bir görev çalışıyor."); return; }
            var window = Game.Find(profile.ProcessName);
            if (window == IntPtr.Zero) { Log("Oyun bulunamadı. Önce 'Oyunu bağla'."); return; }

            var source = running = new CancellationTokenSource();
            try
            {
                Log(name + " başladı.");
                if (!Game.BringToFront(window)) throw new InvalidOperationException("Oyun öne getirilemedi.");
                await Task.Delay(Game.FocusDelayMs, source.Token);
                await Task.Run(() => work(new Game(window, source.Token)), source.Token);
                Log(name + " bitti.");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { DevLog.Error("Görev:" + name, ex); Log(name + " durdu: " + ex.Message + " (ayrıntı: nayt1.debug.log)"); }
            finally
            {
                running = null;
                source.Dispose();
            }
        }

        void Stop(string reason)
        {
            if (reason == "Durduruldu.") auto.Checked = hammer.Checked = false;
            if (running == null || running.IsCancellationRequested) return;
            running.Cancel();
            Log(reason);
        }

        async void Watch(object sender, EventArgs e)
        {
            if (running != null) { status.Text = "Görev çalışıyor"; return; }
            if (watching) return;
            var window = Game.Find(profile.ProcessName);
            if (window == IntPtr.Zero || Game.Foreground != window)
            {
                status.Text = window == IntPtr.Zero ? "Oyun bulunamadı" : "Oyun arkada; göstergeler izlenmiyor";
                fullBag.Reset();
                brokenWeapon.Reset();
                return;
            }

            watching = true;
            try
            {
                double opacity = 0, redness = 0;
                IntPtr handle = window;
                var game = new Game(handle, CancellationToken.None);
                await Task.Run(() =>
                {
                    using (var frame = game.Capture())
                    {
                        using (var frameBag = bagIndicator.Read(frame))
                            if (frameBag != null) opacity = Vision.BagOpacity(frameBag);
                        using (var frameDur = durabilityIndicator.Read(frame))
                            if (frameDur != null) redness = Vision.SwordRedness(frameDur);
                    }
                });
                if (running != null) return; // Task was started during monitoring

                bool full = fullBag.Update(opacity, DateTime.UtcNow, profile.BagOpacity, profile.BagSeconds);
                bool broken = brokenWeapon.Update(redness, DateTime.UtcNow, profile.SwordRedness, profile.BagSeconds);
                status.Text = "Çanta: " + opacity.ToString("0.00") + (full ? " (DOLU)" : "") +
                    "   Silah: " + redness.ToString("0") + (broken ? " (KIRIK)" : "");

                // Aynı durum için tekrar tekrar deneme: gösterge bir kez sönmeden yeniden tetiklenmez.
                if (redness < profile.SwordRedness) hammered = false;
                if (broken && hammer.Checked && !hammered && profile.HammerKey != null && Game.Foreground == handle)
                {
                    hammered = true;
                    // Tek tuş olduğu için görev açılmaz; kullanıcı oynarken de çalışır.
                    // Skill barı F tuşuyla sayfa değiştirir; hammer'ın sayfasına geçip rakamına bas.
                    if (profile.HammerPage != null && profile.HammerPage.StartsWith("F"))
                    {
                        game.Press((Keys)Enum.Parse(typeof(Keys), profile.HammerPage));
                        await Task.Delay(150);
                    }
                    game.Press((Keys)Enum.Parse(typeof(Keys), "D" + profile.HammerKey));
                    Log("Silah kırık: hammer tuşuna (" + profile.HammerKey + ") basıldı.");
                }

                if (opacity < profile.BagOpacity) handled = false;
                if (full && auto.Checked && !handled)
                {
                    handled = true;
                    Start("Otomatik aktarım", g => new StoreTask(g, profile, Log).Run());
                }
            }
            catch (InvalidOperationException ex) { status.Text = ex.Message; }
            catch (System.ComponentModel.Win32Exception ex) { status.Text = ex.Message; }
            catch (ExternalException) { status.Text = "Ekran alınamadı"; }
            catch (Exception ex) { status.Text = "Hata: " + ex.Message; }
            finally { watching = false; }
        }

        private void InitializeTray()
        {
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("Göster", null, (s, e) =>
            {
                Show();
                WindowState = FormWindowState.Normal;
            });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Çıkış", null, (s, e) => Application.Exit());

            trayIcon = new NotifyIcon
            {
                Icon = this.Icon,
                Visible = false,
                ContextMenuStrip = trayMenu,
                Text = "Nayt1 - Çalışıyor"
            };
            trayIcon.DoubleClick += (s, e) =>
            {
                Show();
                WindowState = FormWindowState.Normal;
            };
        }

        private void BtnExportProfile_Click(object sender, EventArgs e)
        {
            Save();
            using var dlg = new SaveFileDialog
            {
                Filter = "JSON profil|*.json|Tüm dosyalar|*.*",
                FileName = "nayt1-profile.json"
            };
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    File.Copy(profilePath, dlg.FileName, true);
                    Log("Profil yedeklendi: " + dlg.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Yedekleme başarısız: " + ex.Message, "Hata",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnImportProfile_Click(object sender, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            {
                Filter = "JSON profil|*.json|Tüm dosyalar|*.*"
            };
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    var imported = Profile.Load(dlg.FileName);
                    if (string.IsNullOrWhiteSpace(imported.ProcessName))
                        throw new InvalidOperationException("Geçersiz profil dosyası.");

                    profile = imported;
                    profile.Save(profilePath);

                    dryRun.Checked = profile.DryRun;
                    hammer.Checked = profile.Hammer;
                    hammerKey.SelectedItem = profile.HammerKey;
                    hammerPage.SelectedItem = profile.HammerPage;
                    ShowItems();

                    Log("Profil yüklendi: " + dlg.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Profil yüklenemedi: " + ex.Message, "Hata",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void Save()
        {
            profile.Save(profilePath);
        }

        void Log(string message)
        {
            // Görevler (StoreTask/DeathTask) bu metodu delege ile çağırır; log satırına Form1.Log değil, mesajı yazan görev kodu işlensin.
            string member = "Log", file = "Form1.cs"; int line = 0;
            try
            {
                var trace = new System.Diagnostics.StackTrace(1, true);
                foreach (var frame in trace.GetFrames())
                {
                    var method = frame.GetMethod();
                    if (method == null || method.DeclaringType == null) continue;
                    var type = method.DeclaringType;
                    if (type == typeof(Form1) || (type.DeclaringType == typeof(Form1))) continue; // Form1 ve onun lambda sınıfları
                    member = method.Name;
                    // async/lambda iç sınıfı ("<RunAsync>d__8") -> asıl metot adı
                    if (type.Name.StartsWith("<") && type.Name.IndexOf('>') > 1) member = type.Name.Substring(1, type.Name.IndexOf('>') - 1);
                    file = frame.GetFileName() ?? ""; line = frame.GetFileLineNumber();
                    break;
                }
            }
            catch { }
            DevLog.Write("UI", message, member, file, line);
            ShowLog(message);
        }

        void ShowLog(string message)
        {
            if (InvokeRequired) { BeginInvoke((Action<string>)ShowLog, message); return; }
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + message;
            logList.Items.Add(line);
            logList.TopIndex = logList.Items.Count - 1;
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "nayt1.log"), DateTime.Now.ToString("yyyy-MM-dd ") + line + Environment.NewLine);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RegisterHotKey(Handle, 1, 0x2 | 0x4, (uint)Keys.Q);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized)
            {
                Hide();
                trayIcon.Visible = true;
            }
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