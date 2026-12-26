using System;
using System.Drawing;

namespace Nayt1
{
    /// <summary>
    /// Aktarımı Genie ile uyumlu yapar: Genie koşup skill basarken VIP penceresi açılmaz ya da hemen kapanır. Genie durdurulmaz;
    /// Attack mode Off yapılır, istenirse belirlenen noktaya yürünür, aktarım yapılır, Attack mode yeniden On yapılır.
    /// HP/MP pot ve heal kullanıcının Skill / Pot sekmesindeki ayarıyla çalışır; burada tuş basılmaz.
    /// </summary>
    public static class GenieCycle
    {
        const int WalkMs = 60000;

        /// <param name="transfer">Aktarım. true dönerse karakter Town'a gitti: Genie durdurulur.</param>
        /// <returns>Aktarım yapıldıysa true; Attack mode kapatılamadığı için yapılmadıysa false.</returns>
        public static bool Run(Game game, Profile profile, Action<string> log, Func<bool> transfer)
        {
            var panel = new GeniePanel(game);
            var state = panel.Read();
            if (state != GenieState.Running)
            {
                log(state == GenieState.Stopped ? "Genie çalışmıyor: Attack ayarına dokunmadan aktarılıyor."
                    : "Genie paneli ekranda bulunamadı: aktarım Genie'ye dokunmadan yapılıyor.");
                transfer();
                return true;
            }
            var attack = new GenieAttack(game, panel);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            bool town = false, finished = false;
            try
            {
                if (!attack.Set(false)) { log("Genie Attack kapatılamadı: iş yapılmadı."); attack.Set(true); finished = true; return false; }
                log("Genie Attack kapatıldı.");
                if (profile.GenieX > 0 && profile.GenieY > 0)
                {
                    game.Wait(400); // başlamış vuruş bitsin
                    if (!new Walker(game, log).WalkTo(new Point(profile.GenieX, profile.GenieY), WalkMs)) log("Aktarım bulunulan yerde yapılıyor.");
                }
                try { town = transfer(); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { DevLog.Error("Genie", ex); log("Aktarım hata verdi (" + ex.Message + "); Genie Attack yine de açılacak."); }

                if (town && !panel.Set(GenieState.Stopped, 3)) log("Karakter Town'da ama Genie durdurulamadı: elle durdurun.");
                finished = true;
                if (attack.Set(true)) log("Genie Attack açıldı (toplam " + (watch.ElapsedMilliseconds / 1000.0).ToString("0") + " sn)" + (town ? "; karakter Town'da, Genie durduruldu." : "."));
                else log("DİKKAT: Genie Attack açılamadı, ayar penceresinden elle On yapın.");
                return true;
            }
            finally
            {
                if (!finished) log("DİKKAT: iş yarıda kesildi, Genie Attack Off kalmış olabilir: ayar penceresinden On yapın.");
            }
        }
    }
}
