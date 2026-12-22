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
        Profile profile;

        readonly FullBagDetector fullBag = new FullBagDetector();
        readonly FullBagDetector brokenWeapon = new FullBagDetector(); // aynı kural: yeterince uzun süre kesintisiz
        readonly Indicator bagIndicator = Indicator.Bag();
        readonly Indicator durabilityIndicator = Indicator.Durability();
        bool watching, hammered;

        // New: Task manager for multi-task execution
        ITaskManager taskManager;

        // Shared cancellation for all tasks
        CancellationTokenSource running;

        bool handled;

        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;
        private bool closingApp;

        public Form1()
        {
            InitializeComponent();
            InitializeTray();
            profile = Profile.Load(Path.Combine(folder, "profile.json"));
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
            currentLevel.ValueChanged += (s, e) => startDeath.Enabled = false;
            targetLevel.ValueChanged += (s, e) => startDeath.Enabled = false;
            targetExp.ValueChanged += (s, e) => startDeath.Enabled = false;
            premium.SelectedIndexChanged += (s, e) => startDeath.Enabled = false;
            premium.SelectedIndex = 1;
            calculate.Click += Calculate;
            startDeath.Click += StartDeath;
            connect.Click += Connect;
            test.Click += (s, e) => Start("Tuş denemesi", game =>
            {
                game.Press((Keys)Enum.Parse(typeof(Keys), profile.InventoryKey, true));
                Log("Inventory tuşu gönderildi. Oyunda pencere açıldı/kapandıysa girdi çalışıyor.");
            });
            scan.Click += (s, e) => Start("Tarama", game => new StoreTask(game, profile, Log).Run());
            transfer.Click += (s, e) => Start("Aktarım", game => new StoreTask(game, profile, Log).Run());
            stop.Click += (s, e) => Stop("Durduruldu.");
            monitor.Tick += Watch;
            monitor.Start();

            // Initialize task manager - this replaces the simple single-task execution
            taskManager = new ParallelTaskExecutor();
            taskManager.TaskStateChanged += OnTaskStateChanged;
            taskManager.TaskCompleted += OnTaskCompleted;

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
        }

        void WireGrid()
        {
            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                var row = grid.Rows[e.RowIndex];
                var item = (Item)row.Tag;
                if (item == null) return;
                item.Label = row.Cells[1].Value as string;
                item.Store = (string)row.Cells[2].Value == "Depola";
                Save();
            };
        }

        Progress Target { get { return new Progress { Level = (int)targetLevel.Value, Exp = (double)targetExp.Value }; } }

        double Loss { get { return new[] { 5, 2.5, 1 }[premium.SelectedIndex]; } }

        void Calculate(object sender, EventArgs e)
        {
            var target = Target;
            int level = (int)currentLevel.Value;
            double loss = Loss;
            Start("Hesaplama", game =>
            {
                var task = new DeathTask(game, level, target, loss, Log);
                var now = new Progress { Level = task.ReadLevel() ?? level, Exp = task.ReadExp() };
                int deaths = Progress.Deaths(now, target, loss);
                BeginInvoke((Action)(() =>
                {
                    currentLevel.Value = now.Level;
                    deathPlan.Text = "Şu an " + now + " → hedef " + target + ": yaklaşık " + deaths + " ölümü";
                    startDeath.Enabled = deaths > 0;
                    Log(deathPlan.Text);
                    Activate();
                }));
                // Return a task result - but we're not using the full task manager for this simple calc
                return Task.CompletedTask;
            });
        }

        void StartDeath(object sender, EventArgs e)
        {
            var target = Target;
            int level = (int)currentLevel.Value;
            double loss = Loss;
            var answer = MessageBox.Show(this,
                deathPlan.Text + "\n\nKaybedilen EXP geri alınamaz.\nGenie ve otomatik pot kapalı, doğma noktası Raon Camp olmalı.\n\nBaşlansın mı?",
                "Ölüm döngüsü", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.OK) return;
            startDeath.Enabled = false;
            // Start death task through task manager using the game window handle
            IntPtr window = Game.Find(profile.ProcessName);
            if (window != IntPtr.Zero)
            {
                _ = taskManager.StartTask(new DeathTask(new Game(window, CancellationToken.None), level, target, loss, Log), TaskPriority.High);
            }
            else
            {
                Log("Oyun bulunamadı. Önce 'Oyunu bağla'.");
                startDeath.Enabled = true;
            }
        }

        /// <summary>
        /// Starts a game task. This is the legacy method - new tasks should use the task manager.
        /// </summary>
        /// <param name="name">Task name.</param>
        /// <param name="work">The work to execute.</param>
        void Start(string name, Action<Game> work)
        {
            // Legacy method - if task manager has running tasks, don't start new simple task
            if (taskManager.HasRunningTasks)
            {
                Log("Başka bir görev çalışıyor.");
                return;
            }

            var window = Game.Find(profile.ProcessName);
            if (window == IntPtr.Zero) { Log("Oyun bulunamadı. Önce 'Oyunu bağla'."); return; }

            // For legacy start method, we use the old pattern but still respect the task manager
            var source = running = new CancellationTokenSource();
            try
            {
                Log(name + " başladı.");
                if (Game.Foreground != window && !Game.Focus(window)) throw new InvalidOperationException("Oyun öne getirilemedi.");
                Task.Delay(700, source.Token).Wait();
                using (new UserInputWatcher(() => Stop("Fare/klavye kullanıldı, görev durdu.")))
                    work(new Game(window, source.Token));
                Log(name + " bitti.");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Log(name + " durdu: " + ex.Message); }
            finally
            {
                running = null;
                source.Dispose();
            }
        }

        void Stop(string reason)
        {
            if (reason == "Durduruldu.") auto.Checked = hammer.Checked = false;
            // Stop all tasks through the task manager
            taskManager.StopAll();
            Log(reason);
        }

        /// <summary>
        /// Called when a task state changes.
        /// </summary>
        void OnTaskStateChanged(string taskId, TaskState newState)
        {
            // Update UI based on state change
            BeginInvoke((Action)(() =>
            {
                Log($"Görev durum değişimi: {taskId} - {newState}");
                // Update button states etc.
                UpdateButtonStates();
            }));
        }

        /// <summary>
        /// Called when a task completes.
        /// </summary>
        void OnTaskCompleted(string taskId, TaskResult result)
        {
            BeginInvoke((Action)(() =>
            {
                Log($"Görev tamamlandı: {taskId} - {result.Message} ({(result.Succeeded ? "başarılı" : result.Failed ? "hata" : "iptal")})");
                UpdateButtonStates();
            }));
        }

        /// <summary>
        /// Updates UI button states based on task manager status.
        /// </summary>
        void UpdateButtonStates()
        {
            bool hasRunning = taskManager.HasRunningTasks;
            startDeath.Enabled = !hasRunning;
            stop.Enabled = hasRunning;
            // Add more button state logic as needed
        }

        async void Watch(object sender, EventArgs e)
        {
            if (taskManager.HasRunningTasks)
            {
                status.Text = "Görev çalışıyor";
                return;
            }
            if (watching) return;
            var window = Game.Find(profile.ProcessName);
            if (window == IntPtr.Zero || Game.Foreground != window)
            {
                status.Text = window == IntPtr.Zero ? "Oyun bulunamadı" : "Oyunarka; göstergeler izlenmiyor";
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
                if (taskManager.HasRunningTasks) return; // Task was started during monitoring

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
                    // New: Start store task through task manager instead of direct call
                    _ = taskManager.StartTask(new StoreTask(game, profile, Log), TaskPriority.Normal);
                }
            }
            catch (InvalidOperationException ex) { status.Text = ex.Message; }
            catch (System.ComponentModel.Win32Exception ex) { status.Text = ex.Message; }
            catch (Exception ex) { status.Text = "Hata: " + ex.Message; }
            finally { watching = false; }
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
                    File.Copy(profile.ProfilePath, dlg.FileName, true);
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
                    profile.Save(profile.ProfilePath);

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
            profile.Save(profile.ProfilePath);
        }

        void Log(string message)
        {
            if (InvokeRequired) { BeginInvoke((Action<string>)Log, message); return; }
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
            if (!closingApp)
            {
                e.Cancel = true;
                Hide();
                trayIcon.Visible = true;
                return;
            }
            Stop("Uygulama kapanıyor.");
            UnregisterHotKey(Handle, 1);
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