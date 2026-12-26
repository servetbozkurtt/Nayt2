using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>Oyunu izleme: çanta, silah, ağırlık ve takılma tetikleri.</summary>
    public partial class Form1
    {
        async void Watch(object sender, EventArgs e)
        {
            if (!connected) return;
            if (running != null) { status.Text = "Görev çalışıyor"; stuckDetector.Reset(); return; }
            if (watching) return;
            var window = Game.Find(profile.ProcessName);
            if (window == IntPtr.Zero || Game.Foreground != window)
            {
                status.Text = window == IntPtr.Zero ? "Oyun bulunamadı" : "Oyun arkada; göstergeler izlenmiyor";
                fullBag.Reset();
                ResetHands();
                stuckDetector.Reset();
                return;
            }

            watching = true;
            try
            {
                double opacity = 0;
                var redness = new double[2]; // sağ, sol
                bool lookStuck = unstuck.Checked && DateTime.UtcNow >= nextStuckLook, genieRuns = false;
                Point? position = null; double? exp = null;
                if (lookStuck) nextStuckLook = DateTime.UtcNow.AddSeconds(1);
                IntPtr handle = window;
                var game = new Game(handle, CancellationToken.None);
                await Task.Run(() =>
                {
                    using (var frame = game.Capture())
                    {
                        if (lookStuck) { position = Hud.Position(frame); exp = Hud.Exp(frame); }
                        using (var frameBag = bagIndicator.Read(frame))
                            if (frameBag != null) opacity = Vision.BagOpacity(frameBag);
                        using (var frameDur = durabilityIndicator.Read(frame))
                            if (frameDur != null)
                            {
                                double right = Vision.SwordRedness(frameDur);
                                double left = Vision.LeftWeaponRedness(frameDur);
                                redness[0] = right; redness[1] = left;
                                if (Math.Abs(right - lastRight) > 8 || Math.Abs(left - lastLeft) > 8)
                                {
                                    lastRight = right; lastLeft = left;
                                    DevLog.Write("Silah", "Kırmızılık değişti: sağ el=" + right.ToString("0.0") + " sol el=" + left.ToString("0.0") + " eşik=" + Vision.BrokenRedness);
                                    if (redness.Max() >= Vision.BrokenRedness && !dumpedDurability)
                                    {
                                        dumpedDurability = true;
                                        try { frameDur.Save(Path.Combine(folder, "debug_durability.png"), System.Drawing.Imaging.ImageFormat.Png); } catch { }
                                    }
                                }
                            }
                    }
                });
                if (running != null) return; // Task was started during monitoring

                bool full = fullBag.Update(opacity, DateTime.UtcNow, profile.BagOpacity, profile.BagSeconds);
                var brokenNow = new bool[2];
                for (int i = 0; i < 2; i++) brokenNow[i] = brokenHands[i].Update(redness[i], DateTime.UtcNow, Vision.BrokenRedness, profile.BagSeconds);
                status.Text = "Çanta: " + opacity.ToString("0.00") + (full ? " (DOLU)" : "") +
                    "   Silah sağ/sol: " + redness[0].ToString("0") + "/" + redness[1].ToString("0") + (brokenNow.Any(b => b) ? " (KIRIK)" : "");

                // Aynı durum için tekrar tekrar deneme: gösterge bir kez sönmeden yeniden tetiklenmez.
                string cause = null;
                for (int i = 0; i < 2; i++)
                {
                    if (redness[i] < Vision.BrokenRedness) hammered[i] = false;
                    if (brokenNow[i] && !hammered[i]) cause = cause == null ? Hands[i] : "iki el";
                }
                if (cause != null && hammer.Checked && profile.HammerKey != null && Game.Foreground == handle)
                {
                    for (int i = 0; i < 2; i++) hammered[i] |= brokenNow[i];
                    // Tek tuş olduğu için görev açılmaz; kullanıcı oynarken de çalışır.
                    // Skill barı F tuşuyla sayfa değiştirir; hammer'ın sayfasına geçip rakamına bas.
                    if (profile.HammerPage != null && profile.HammerPage.StartsWith("F"))
                    {
                        game.Press((Keys)Enum.Parse(typeof(Keys), profile.HammerPage));
                        await Task.Delay(150);
                    }
                    game.Press((Keys)Enum.Parse(typeof(Keys), "D" + profile.HammerKey));
                    Log("Silah kırık (" + cause + "): hammer tuşuna (" + profile.HammerKey + ") basıldı.");
                }

                if (opacity < profile.BagOpacity || DateTime.UtcNow - handledAt > TimeSpan.FromMinutes(RetryMinutes)) handled = false;
                if (full && auto.Checked && !handled)
                {
                    handled = true; handledAt = DateTime.UtcNow;
                    Start("Otomatik aktarım", g => Transfer(g, new StoreTask(g, profile, Log) { TrashAll = true }), TabVip);
                }
                else if (full && autoTrash.Checked && !handled && profile.Items.Any(i => i.Trash && !i.Store))
                {
                    handled = true; handledAt = DateTime.UtcNow;
                    Start("Çanta dolu: çöpe atma", g =>
                    {
                        var task = new StoreTask(g, profile, Log) { WeightOnly = true, TrashAll = true };
                        if (profile.TownWhenFull) Transfer(g, task); else task.Run(); // Town yoksa VIP açılmaz, Genie'ye dokunmaya gerek yok
                    }, TabVip);
                }
                else if (full && town.Checked && !handled)
                {
                    handled = true; handledAt = DateTime.UtcNow;
                    Start("Çanta dolu: Town kontrolü", g => Transfer(g, new StoreTask(g, profile, Log) { CheckOnly = true }), TabVip);
                }
                else if (autoTrash.Checked && DateTime.UtcNow >= nextWeightCheck && profile.Items.Any(i => i.Trash && !i.Store))
                {
                    // Ağırlık yazısı yalnızca envanter açıkken okunabilir: aralıklı açıp bakılır (açıksa kapatılmaz).
                    nextWeightCheck = DateTime.UtcNow.AddSeconds(WeightCheckSeconds);
                    Start("Ağırlık kontrolü", g => new StoreTask(g, profile, Log) { WeightOnly = true }.Run(), TabVip, true);
                }
                else if (lookStuck && stuckDetector.Update(position, exp, DateTime.UtcNow, profile.UnstuckSeconds))
                {
                    // Genie'nin durumu pahalı arama ister: yalnızca takılma şüphesinde bakılır. Genie kapalıyken duran karaktere dokunulmaz.
                    await Task.Run(() => genieRuns = new GeniePanel(game).Read() == GenieState.Running);
                    stuckDetector.Reset(); // sonuç ne olursa olsun yeniden süre dolsun
                    if (genieRuns && running == null && unstuck.Checked) Start("Takılma kurtarma", Rescue, TabVip);
                }
            }
            catch (InvalidOperationException ex) { status.Text = ex.Message; }
            catch (System.ComponentModel.Win32Exception ex) { status.Text = ex.Message; }
            catch (ExternalException) { status.Text = "Ekran alınamadı"; }
            catch (Exception ex) { status.Text = "Hata: " + ex.Message; }
            finally { watching = false; }
        }
    }
}
