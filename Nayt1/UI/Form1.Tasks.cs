using System;
using System.Threading;
using System.Threading.Tasks;

namespace Nayt1
{
    /// <summary>Oyuna bağlanma, görev başlatma/durdurma ve görevlerin kendisi.</summary>
    public partial class Form1
    {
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
                connected = true;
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
        async void Start(string name, Action<Game> work, string tab = null, bool quiet = false)
        {
            if (running != null) { Log("Başka bir görev çalışıyor."); return; }
            if (!connected) { Log("Bağlantı kesik (Durdur'a basıldı): önce 'Oyunu bağla'."); return; }
            var window = Game.Find(profile.ProcessName);
            if (window == IntPtr.Zero) { Log("Oyun bulunamadı. Önce 'Oyunu bağla'."); return; }

            var source = running = new CancellationTokenSource();
            runningTab = tab;
            try
            {
                if (!quiet) Log(name + " başladı.");
                if (!Game.BringToFront(window)) throw new InvalidOperationException("Oyun öne getirilemedi.");
                await Task.Delay(Game.FocusDelayMs, source.Token);
                await Task.Run(() => work(new Game(window, source.Token)), source.Token);
                if (!quiet) Log(name + " bitti.");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { DevLog.Error("Görev:" + name, ex); Log(name + " durdu: " + ex.Message + " (ayrıntı: nayt1.debug.log)"); }
            finally
            {
                running = null;
                runningTab = null;
                source.Dispose();
            }
        }

        void Stop(string reason)
        {
            if (reason == "Durduruldu.")
            {
                // Genel durdur: oyunla her türlü etkileşimi keser (görev, otomatik aktarım, hammer, skill/pot, kayıt) ve bağlantıyı düşürür.
                auto.Checked = hammer.Checked = false;
                autoTrash.Checked = false; town.Checked = false; unstuck.Checked = false;
                skillPage.Stop();
                capturePage.Stop();
                connected = false;
                status.Text = "Bağlantı kesildi: devam için 'Oyunu bağla'.";
                DevLog.Write("UI", "GENEL DURDUR: görev, otomatik aktarım, hammer, skill/pot ve kayıt durduruldu; bağlantı düşürüldü.");
                Log("Genel durdur: her şey durdu, oyunla bağlantı kesildi. Devam için 'Oyunu bağla'.");
            }
            if (running == null || running.IsCancellationRequested) return;
            running.Cancel();
            Log(reason);
        }

        /// <summary>Yalnızca bu sekmenin işlerini durdurur; diğer sekmelerdeki görevler/izleme çalışmaya devam eder.</summary>
        void StopTab(string tab)
        {
            DevLog.Write("UI", "Sekme durdur: " + tab + " (çalışan görev sekmesi=" + (runningTab ?? "yok") + ")");
            switch (tab)
            {
                case TabVip: unstuck.Checked = false; auto.Checked = false; autoTrash.Checked = false; town.Checked = false; break;
                case "Skill": skillPage.Stop(); hammer.Checked = false; break;
            }
            if ((tab == TabVip || tab == TabDeath) && running != null && runningTab == tab && !running.IsCancellationRequested)
            {
                running.Cancel();
                Log(tab + " sekmesi durduruldu.");
            }
            else Log(tab + " sekmesi durduruldu (bu sekmede çalışan görev yok ya da kapatıldı).");
        }

        /// <summary>Aktarım; kullanıcı istediyse süresince Genie Attack kapatılır.</summary>
        void Transfer(Game game, StoreTask task)
        {
            task.CheckFull = profile.TownWhenFull;
            game.PauseLog = Log; // aktarım yarıda kalmasın: oyun arkaya düşerse Genie, yürüyüş, VIP ve Town olduğu yerde bekler
            Func<bool> work = () =>
            {
                task.Run();
                if (!task.AllFull) return false;
                if (profile.DryRun) { Log("DENEME: her yer dolu, Town atılacaktı."); return false; }
                return new Town(game, Log, folder).Go();
            };
            // Yapacak iş yoksa ya da deneme modundaysa Genie'ye dokunma.
            if (profile.GenieControl && !profile.DryRun && (task.HasWork || task.CheckFull)) GenieCycle.Run(game, profile, Log, work);
            else work();
        }

        /// <summary>Genie'nin takılan karakterini kurtarır: Attack Off, açık yöne yürü, Attack On.</summary>
        void Rescue(Game game)
        {
            game.PauseLog = Log;
            double? hp, mp;
            using (var frame = game.Capture()) Hud.Vitals(frame, out hp, out mp);
            if (hp == null) { Log("Karakter ölü görünüyor: kurtarma yapılmadı."); return; }
            GenieCycle.Run(game, new Profile(), Log, () =>
            {
                var walker = new Walker(game, Log);
                var here = walker.Position();
                rescues = here != null && Walker.Distance(here.Value, lastStuck) < 15 ? rescues + 1 : 0;
                if (here != null) lastStuck = here.Value;
                walker.Escape(Math.Min(24, 8 + 4 * rescues), rescues);
                return false;
            });
        }
    }
}
