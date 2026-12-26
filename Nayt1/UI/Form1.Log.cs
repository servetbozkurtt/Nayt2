using System;
using System.IO;

namespace Nayt1
{
    /// <summary>Günlük penceresi ve log dosyası.</summary>
    public partial class Form1
    {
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
    }
}
