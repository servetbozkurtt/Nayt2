using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>
    /// "Kayıt" sekmesi: oyun penceresini saniyede 30 kare kaydeder ve her karede fare konumunu,
    /// basılı fare düğmelerini ve tuşları events.csv'ye yazar. Kareler proje klasöründeki captures\ altına
    /// JPEG (kalite 95) olarak yazılır; böylece kullanıcı oyunu oynarken yaptıklarından öğrenilebilir.
    /// Kayıt F9 ile de durdurulur (Nayt1 penceresi oyunu örtebilir).
    /// </summary>
    public class CapturePage : TabPage
    {
        const int Fps = 30;
        const int StopKey = 0x78; // F9

        readonly Func<string> processName;
        readonly Action<string> log;
        readonly Button toggle = new Button { Text = "Kaydı başlat", AutoSize = true };
        readonly Label status = new Label { AutoSize = true, Text = "Hazır." };
        volatile bool stopRequested;
        bool recording;

        public CapturePage(Func<string> processName, Action<string> log)
        {
            Text = "Kayıt";
            this.processName = processName;
            this.log = log;

            var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(8) };
            panel.Controls.Add(new Label { AutoSize = true, Text = "Kaydı başlat, oyuna geç ve normal oyna. Durdurmak için buraya dön ya da F9'a bas.\r\nSaniyede " + Fps + " kare + fare/tuş olayları kaydedilir." });
            panel.Controls.Add(toggle);
            panel.Controls.Add(status);
            Controls.Add(panel);
            toggle.Click += (s, e) => { if (recording) stopRequested = true; else Begin(); };
        }

        /// <summary>Kayıt sürüyorsa durdurur.</summary>
        public void Stop() { if (recording) stopRequested = true; }

        static string CaptureRoot()
        {
            for (var dir = new DirectoryInfo(Application.StartupPath); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "Nayt1.csproj"))) return Path.Combine(dir.FullName, "captures");
            return Path.Combine(Application.StartupPath, "captures");
        }

        void Begin()
        {
            var window = Game.Find(processName());
            if (window == IntPtr.Zero) { status.Text = "Oyun bulunamadı. Önce 'Oyunu bağla'."; return; }
            string folder = Path.Combine(CaptureRoot(), DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(folder);
            recording = true;
            stopRequested = false;
            toggle.Text = "Kaydı durdur";
            status.Text = "Kaydediliyor...";
            var thread = new Thread(() => Record(window, folder)) { IsBackground = true, Name = "Kayıt" };
            thread.Start();
        }

        void Record(IntPtr window, string folder)
        {
            var game = new Game(window, CancellationToken.None);
            var queue = new BlockingCollection<Tuple<Bitmap, int>>(60);
            var jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            var quality = new EncoderParameters(1);
            quality.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L);

            var writer = new Thread(() =>
            {
                foreach (var item in queue.GetConsumingEnumerable())
                    using (item.Item1) item.Item1.Save(Path.Combine(folder, "kare_" + item.Item2.ToString("00000") + ".jpg"), jpeg, quality);
            }) { IsBackground = true };
            writer.Start();

            int frames = 0, dropped = 0;
            string error = null;
            Size size = Size.Empty;
            using (var events = new StreamWriter(Path.Combine(folder, "events.csv"), false, new UTF8Encoding(true)))
            {
                events.WriteLine("kare,ms,fareX,fareY,fare,tuslar");
                var clock = Stopwatch.StartNew();
                bool stopWasDown = (GetAsyncKeyState(StopKey) & 0x8000) != 0;
                try
                {
                    while (!stopRequested)
                    {
                        bool stopDown = (GetAsyncKeyState(StopKey) & 0x8000) != 0;
                        if (stopDown && !stopWasDown) break;
                        stopWasDown = stopDown;

                        long ms = clock.ElapsedMilliseconds;
                        var client = game.Client();
                        var bmp = game.Capture();
                        size = bmp.Size;
                        POINT cursor;
                        GetCursorPos(out cursor);
                        events.WriteLine(string.Join(",", frames, ms, cursor.X - client.X, cursor.Y - client.Y, Buttons(), Keys()));
                        if (queue.TryAdd(Tuple.Create(bmp, frames), 0)) frames++;
                        else { bmp.Dispose(); dropped++; }

                        if (frames % Fps == 0) Report("Kaydediliyor... " + frames / Fps + " sn, " + frames + " kare" + (dropped > 0 ? ", atlanan: " + dropped : ""));

                        // sabit 30 kare/sn: bir sonraki kare zamanına kadar bekle
                        long next = (frames + dropped + 1) * 1000L / Fps;
                        int wait = (int)(next - clock.ElapsedMilliseconds);
                        if (wait > 0) Thread.Sleep(wait);
                    }
                }
                catch (Exception ex) { error = ex.Message; }
            }
            queue.CompleteAdding();
            writer.Join();

            string result = (error == null ? "Bitti. " : "Hata: " + error + ". ") + frames + " kare (" + size.Width + "x" + size.Height + "), atlanan " + dropped + ". Klasör: " + folder;
            BeginInvoke((Action)(() =>
            {
                recording = false;
                toggle.Text = "Kaydı başlat";
                status.Text = result;
                log("Kayıt: " + result);
            }));
        }

        void Report(string text) { BeginInvoke((Action)(() => status.Text = text)); }

        static string Buttons()
        {
            string s = "";
            if ((GetAsyncKeyState(0x01) & 0x8000) != 0) s += "L";
            if ((GetAsyncKeyState(0x02) & 0x8000) != 0) s += "R";
            if ((GetAsyncKeyState(0x04) & 0x8000) != 0) s += "M";
            return s;
        }

        static string Keys()
        {
            var down = new System.Collections.Generic.List<string>();
            for (int vk = 8; vk < 255; vk++)
            {
                if (vk == 0x01 || vk == 0x02 || vk == 0x04 || vk == StopKey) continue;
                if ((GetAsyncKeyState(vk) & 0x8000) != 0) down.Add(((System.Windows.Forms.Keys)vk).ToString());
            }
            return string.Join("+", down);
        }

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT point);
    }
}
