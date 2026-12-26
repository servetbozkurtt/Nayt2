using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>Ölüm sekmesi: seviye, hesap ve döngüyü başlatma.</summary>
    public partial class Form1
    {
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
            Point? hunt = profile.DeathX > 0 && profile.DeathY > 0 ? new Point(profile.DeathX, profile.DeathY) : (Point?)null;
            Action gate = null;
            if (profile.DeathGate) gate = () => SkillBar.Press(game, profile.GatePage, profile.GateKey);
            return new DeathTask(game, target, loss, Log, knownLevel, hunt, gate);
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
            Start("Ölüm döngüsü", game => NewDeathTask(game, target, loss, knownLevel).Run(), TabDeath);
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
    }
}
