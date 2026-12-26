using System;
using System.IO;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>Profil yedekleme ve yükleme.</summary>
    public partial class Form1
    {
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
                    alwaysOnTop.Checked = profile.AlwaysOnTop;
                    moveOthers.Checked = profile.MoveOthers;
                    autoTrash.Checked = profile.AutoTrash;
                    town.Checked = profile.TownWhenFull;
                    showProfile();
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
    }
}
