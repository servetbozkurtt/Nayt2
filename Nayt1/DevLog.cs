using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>
    /// Geliştirici günlüğü (nayt1.debug.log, exe klasöründe). Kullanıcıya gösterilen sade nayt1.log'dan ayrıdır:
    /// zaman damgası (ms), iş parçacığı, bileşen, ölçülen süreler, koordinatlar, eşleşme skorları ve
    /// istisnaların tam yığın izi burada. Bir hata olduğunda önce bu dosya okunur.
    /// Biçim: "2026-12-23 16:01:02.123 [T05] [Alan] mesaj"
    /// </summary>
    public static class DevLog
    {
        const long MaxBytes = 8 * 1024 * 1024;
        static readonly object gate = new object();
        static string path;

        public static string Path_ { get { return path; } }

        public static void Start()
        {
            path = System.IO.Path.Combine(Application.StartupPath, "nayt1.debug.log");
            try
            {
                // Dosya çok büyürse eskiyi .old yap (tek yedek).
                var info = new FileInfo(path);
                if (info.Exists && info.Length > MaxBytes)
                {
                    string old = path + ".old";
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(path, old);
                }
            }
            catch { }

            Write("Oturum", "==================== YENİ OTURUM ====================");
            Write("Oturum", "Sürüm=" + typeof(DevLog).Assembly.GetName().Version + " exe=" + Application.ExecutablePath);
            Write("Oturum", "OS=" + Environment.OSVersion + " 64bit=" + Environment.Is64BitProcess + " CLR=" + Environment.Version
                + " kullanıcı yönetici mi=" + IsAdmin());
            foreach (var screen in Screen.AllScreens)
                Write("Oturum", "Ekran " + screen.DeviceName + " sınır=" + screen.Bounds + " birincil=" + screen.Primary);
            Write("Oturum", "VirtualScreen=" + SystemInformation.VirtualScreen);

            Application.ThreadException += (s, e) => Error("Yakalanmamış(UI)", e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Error("Yakalanmamış(domain)", e.ExceptionObject as Exception);
        }

        static bool IsAdmin()
        {
            try
            {
                using (var id = System.Security.Principal.WindowsIdentity.GetCurrent())
                    return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        /// <summary>
        /// Satır biçimi: zaman [iş parçacığı] [alan] mesaj  @Sınıf.Metot:satır
        /// Sonundaki @... kaydı yazan kod yeridir (derleme anında eklenir): hata ayıklarken doğrudan oraya gidilir.
        /// </summary>
        public static void Write(string area, string message,
            [System.Runtime.CompilerServices.CallerMemberName] string member = "",
            [System.Runtime.CompilerServices.CallerFilePath] string file = "",
            [System.Runtime.CompilerServices.CallerLineNumber] int lineNumber = 0)
        {
            if (path == null) return;
            string where = "  @" + System.IO.Path.GetFileNameWithoutExtension(file) + "." + member + ":" + lineNumber;
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [T" + Thread.CurrentThread.ManagedThreadId.ToString("00") + "] [" + area + "] " + message + where + Environment.NewLine;
            try { lock (gate) File.AppendAllText(path, line, Encoding.UTF8); }
            catch { }
        }

        /// <summary>İstisna: tür, mesaj, HRESULT ve tam yığın izi (iç istisnalar dahil).</summary>
        public static void Error(string area, Exception ex, string context = null)
        {
            if (ex == null) { Write(area, "HATA (istisna nesnesi yok) " + context); return; }
            var sb = new StringBuilder();
            sb.Append("HATA ").Append(context == null ? "" : context + " | ");
            sb.Append(ex.GetType().FullName).Append(": ").Append(ex.Message).Append(" HRESULT=0x").Append(ex.HResult.ToString("X8"));
            sb.AppendLine();
            sb.Append(ex.ToString());
            Write(area, sb.ToString());
        }

        /// <summary>using (DevLog.Time("Alan", "etiket")) { ... } -> bitince süreyi yazar.</summary>
        public static IDisposable Time(string area, string label)
        {
            return new Timer(area, label);
        }

        sealed class Timer : IDisposable
        {
            readonly string area, label;
            readonly Stopwatch watch = Stopwatch.StartNew();
            public Timer(string area, string label) { this.area = area; this.label = label; }
            public void Dispose() { Write(area, label + " bitti, " + watch.ElapsedMilliseconds + " ms"); }
        }
    }
}
