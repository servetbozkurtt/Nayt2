using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>Oyunla tek temas: ekrandan kare almak ve SendInput ile tuş/fare göndermek.</summary>
    public class Game
    {
        /// <summary>Bekleme, ekrandan okunan plana göre yapılacak girdinin önüne girdi: plan eskimiş olabilir, yeniden bakılmalı.</summary>
        public class PlanChangedException : Exception { public PlanChangedException() : base("Oyun arkada kaldı: ekrana yeniden bakılmalı.") { } }

        /// <summary>
        /// Verilirse oyun arkadayken girdi/kare hata vermez: basılı tuşlar bırakılır, oyun öne gelene kadar tam o yerde beklenir.
        /// Kullanıcıya mesaj buraya yazılır.
        /// </summary>
        public Action<string> PauseLog;
        /// <summary>Kaç kez beklendi. Okunan ekrana göre plan yapan kod, planı uygularken değişip değişmediğine bakar (<see cref="WithPlan"/>).</summary>
        public int Pauses { get; private set; }
        /// <summary>Beklemede geçen toplam süre: süre ölçen kod bunu düşmeli.</summary>
        public long PausedMs { get; private set; }
        readonly System.Collections.Generic.List<Keys> held = new System.Collections.Generic.List<Keys>();
        int plan = -1;

        /// <summary>Girdiyi yalnızca plan yapıldığından beri hiç beklenmediyse gönderir; yoksa hiçbir şeye basmadan PlanChangedException.</summary>
        public void WithPlan(int pauses, Action input)
        {
            plan = pauses;
            try { input(); }
            finally { plan = -1; }
        }

        void CheckPlan()
        {
            if (plan >= 0 && plan != Pauses) throw new PlanChangedException();
            plan = -1; // girdi başladı: gerisi tamamlanır
        }

        void Pause()
        {
            var watch = Stopwatch.StartNew();
            var keys = held.ToArray();
            foreach (var k in keys) Release(k); // karakter arkada yürümeye devam etmesin
            DevLog.Write("Oyun", "Oyun arkada: bekleniyor. Bırakılan tuşlar=[" + string.Join(",", keys) + "]");
            PauseLog("Oyun arkada kaldı: öne gelince devam edilecek (vazgeçmek için Durdur).");
            try { WaitForFront(); }
            finally { Pauses++; PausedMs += watch.ElapsedMilliseconds; }
            foreach (var k in keys) Key(k, 0x8);
            PauseLog("Oyun öne geldi: devam ediliyor.");
        }

        readonly CancellationToken cancel;
        public IntPtr Window { get; private set; }

        public Game(IntPtr window, CancellationToken cancel)
        {
            Window = window;
            this.cancel = cancel;
        }

        public static IntPtr Find(string processName)
        {
            foreach (var p in Process.GetProcessesByName(processName))
                if (p.MainWindowHandle != IntPtr.Zero) return p.MainWindowHandle;
            return IntPtr.Zero;
        }

        public static IntPtr Foreground { get { return GetForegroundWindow(); } }

        public static string ProcessNameOf(IntPtr window)
        {
            uint id;
            GetWindowThreadProcessId(window, out id);
            using (var p = Process.GetProcessById((int)id)) return p.ProcessName;
        }

        /// <summary>
        /// Açıkken kare de yalnızca oyun öndeyken alınır: kare ekrandan kopyalanır, oyun arkadaysa öndeki pencerenin görüntüsü okunurdu.
        /// </summary>
        public bool CaptureOnlyInFront;

        public bool InFront { get { return GetForegroundWindow() == Window; } }

        /// <summary>Oyun öne gelene (ve küçültülmüşse geri açılana) kadar bekler; Durdur ile kesilir.</summary>
        public void WaitForFront()
        {
            while (true)
            {
                while (!InFront) Sleep(200);
                Sleep(600); // pencere çizilsin; kısa süreli öne gelme sayılmasın
                RECT r;
                if (InFront && GetClientRect(Window, out r) && r.Right > 0 && r.Bottom > 0) return;
            }
        }

        void EnsureCanCapture()
        {
            if (PauseLog != null) { while (!InFront) Pause(); return; }
            if (CaptureOnlyInFront && !InFront) throw new InvalidOperationException("Oyun öndeki pencere değil; görüntü alınmadı.");
        }

        public static bool Focus(IntPtr window) { return SetForegroundWindow(window); }

        /// <summary>Pencere zaten öndeyse true; değilse öne getirmeyi dener. Görev başlatan her yer bunu kullanır.</summary>
        public static bool BringToFront(IntPtr window) { return Foreground == window || Focus(window); }

        /// <summary>Pencere öne geçtikten sonra girdi göndermeden önce beklenen süre.</summary>
        public const int FocusDelayMs = 200;

        public Rectangle Client()
        {
            RECT r;
            var origin = Point.Empty;
            if (!GetClientRect(Window, out r) || !ClientToScreen(Window, ref origin))
            {
                DevLog.Write("Oyun", "Client() başarısız: pencere=0x" + Window.ToString("X") + " win32hata=" + Marshal.GetLastWin32Error());
                throw new InvalidOperationException("Oyun penceresi bulunamıyor.");
            }
            if (r.Right == 0 || r.Bottom == 0)
            {
                DevLog.Write("Oyun", "Client() boyutu 0 (pencere küçültülmüş olabilir): " + r.Right + "x" + r.Bottom);
                throw new InvalidOperationException("Oyun penceresi küçültülmüş.");
            }
            return new Rectangle(origin, new Size(r.Right, r.Bottom));
        }

        public Bitmap Capture() { return CaptureInFront(CaptureAll); }

        /// <summary>Kopyalama sırasında oyun arkaya düştüyse kare atılıp yeniden alınır (PauseLog verilmişse).</summary>
        Bitmap CaptureInFront(Func<Bitmap> take)
        {
            while (true)
            {
                EnsureCanCapture();
                Bitmap frame;
                try { frame = take(); }
                catch (InvalidOperationException) when (PauseLog != null && !InFront) { continue; } // küçültüldü
                if (PauseLog == null) { EnsureCanCapture(); return frame; }
                if (InFront) return frame;
                frame.Dispose();
            }
        }

        Bitmap CaptureAll()
        {
            var watch = Stopwatch.StartNew();
            var client = Client();
            var bmp = new Bitmap(client.Width, client.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
                g.CopyFromScreen(client.Location, Point.Empty, client.Size);
            if (watch.ElapsedMilliseconds > 100)
                DevLog.Write("Oyun", "Capture YAVAŞ: " + watch.ElapsedMilliseconds + " ms, istemci=" + client);
            return bmp;
        }

        /// <summary>Yalnızca istemci içindeki bölgeyi yakalar (tam kareden çok daha hızlı). Bölge istemciye göre; kırpılmış hâli döner.</summary>
        public Bitmap Capture(Rectangle region) { return CaptureInFront(() => CaptureRegion(region)); }

        Bitmap CaptureRegion(Rectangle region)
        {
            var client = Client();
            region.Intersect(new Rectangle(0, 0, client.Width, client.Height));
            var bmp = new Bitmap(Math.Max(1, region.Width), Math.Max(1, region.Height), System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
                g.CopyFromScreen(client.X + region.X, client.Y + region.Y, 0, 0, region.Size);
            return bmp;
        }

        public void Wait(int ms)
        {
            if (PauseLog == null || held.Count == 0) { Sleep(ms); return; }
            // Tuş basılıyken (yürürken, dönerken) oyun arkaya düşerse tuş hemen bırakılmalı: kısa dilimlerle bak.
            for (int left = ms; left > 0; left -= 50)
            {
                while (!InFront) Pause();
                Sleep(Math.Min(50, left));
            }
        }

        void Sleep(int ms)
        {
            if (cancel.WaitHandle.WaitOne(ms)) cancel.ThrowIfCancellationRequested();
        }

        void EnsureCanSend()
        {
            cancel.ThrowIfCancellationRequested();
            if (PauseLog != null) { while (!InFront) Pause(); return; }
            var front = GetForegroundWindow();
            if (front != Window)
            {
                string who;
                try { who = ProcessNameOf(front); } catch { who = "?"; }
                DevLog.Write("Oyun", "Girdi ENGELLENDİ: öndeki pencere 0x" + front.ToString("X") + " (" + who + "), oyun penceresi 0x" + Window.ToString("X") + ".");
                throw new InvalidOperationException("Oyun öndeki pencere değil; girdi gönderilmedi.");
            }
        }

        public void Press(Keys key)
        {
            Hold(key, 60);
        }

        public void Hold(Keys key, int ms)
        {
            DevLog.Write("Oyun", "Tuş basılıyor: " + key + " süre=" + ms + " ms");
            KeyDown(key);
            try { Wait(ms); }
            finally { KeyUp(key); }
        }

        /// <summary>Tuşu basılı bırakır; çağıran <see cref="KeyUp"/>'ı finally içinde çağırmalı (yoksa karakter yürümeye devam eder).</summary>
        public void KeyDown(Keys key) { EnsureCanSend(); CheckPlan(); Key(key, 0x8); held.Add(key); }

        public void KeyUp(Keys key) { held.Remove(key); Release(key); }

        /// <summary>
        /// Oyun arkadayken tuşun bırakıldığını duymaz, karakter yürümeyi sürdürür (öne gelince bile). O durumda oyun ~0,1 sn öne
        /// alınıp tuşa basılıp bırakılır, sonra kullanıcının penceresi geri verilir.
        /// </summary>
        void Release(Keys key)
        {
            Key(key, 0x8 | 0x2);
            var other = GetForegroundWindow();
            if (other == Window) return;
            const int step = 40;
            Focus(Window);
            Thread.Sleep(step);
            bool reached = InFront;
            if (reached)
            {
                Key(key, 0x8);
                Thread.Sleep(step);
                Key(key, 0x8 | 0x2);
                Thread.Sleep(step);
                if (other != IntPtr.Zero) Focus(other);
            }
            DevLog.Write("Oyun", "Oyun arkadayken " + key + " bırakıldı: " + (reached ? "oyuna iletildi." : "oyuna İLETİLEMEDİ, karakter yürüyor olabilir."));
        }

        static void Key(Keys key, uint flags)
        {
            Send(new INPUT { type = 1, u = new InputUnion { ki = new KEYBDINPUT { wScan = (ushort)MapVirtualKey((uint)key, 0), dwFlags = flags } } });
        }

        /// <summary>Düğme/pencere tıklaması: yavaş ve güvenilir (üstünde bekler, bırakınca imleci oynatmaz).</summary>
        public void Click(Point p) { Button(p, 0x2, 0x4, false); }

        /// <summary>Basılı tutma süresi verilen yavaş tıklama (tıklamayı algılamayan düğmeler için uzatılır).</summary>
        public void Click(Point p, int holdMs) { Button(p, 0x2, 0x4, false, holdMs); }

        /// <summary>Eşya (yuva) sağ tıklaması: hızlı. Yuvalar düğme gibi hover/uzun basma beklemiyor.</summary>
        public void RightClick(Point p) { Button(p, 0x8, 0x10, true); }

        // Oyun arayüzü fareyi kare kare okur. Kayıtta elle yapılan başarılı tıklama: önce düğmenin üstüne gelinip
        // (vurgu yanıyor), ~150-200 ms basılı tutulmuş ve bırakıldıktan sonra imleç düğmenin üstünde kalmış.
        // Önceki kod 50 ms üzerinde durup 60 ms basıyor, hemen sonra imleci park ediyordu: oyun tıklamayı iptal ediyordu
        // (düğme gri oldu ama pencere açılmadı).
        const int HoverMs = 200, HoldMs = 150, SettleMs = 300;

        void Button(Point p, uint down, uint up, bool fast, int holdOverride = 0)
        {
            int hover = fast ? 40 : HoverMs, hold = holdOverride > 0 ? holdOverride : fast ? 50 : HoldMs, settle = fast ? 0 : SettleMs;
            DevLog.Write("Oyun", (down == 0x2 ? "Sol" : "Sağ") + " tık: istemci=" + p + " ekran=" + new Point(Client().X + p.X, Client().Y + p.Y));
        again:
            Move(p);
            Wait(hover);
            // Kullanıcı fareyi oynattıysa (kayıtta tıklama anında imleç başka yere kaymıştı) tekrar hedefe götür.
            for (int fix = 1; fix <= 3; fix++)
            {
                POINT cursor;
                GetCursorPos(out cursor);
                var client = Client();
                int off = Math.Abs(cursor.X - (client.X + p.X)) + Math.Abs(cursor.Y - (client.Y + p.Y));
                if (off <= 3) break;
                DevLog.Write("Oyun", "İmleç hedeften " + off + " px kaymış (fare elle oynatılmış olabilir), yeniden götürülüyor (" + fix + "/3).");
                Move(p);
                Wait(hover);
            }
            int before = Pauses;
            EnsureCanSend();
            if (before != Pauses) goto again; // beklerken imleci kullanıcı oynattı
            CheckPlan();
            Mouse(down);
            try { Wait(hold); }
            finally { Mouse(up); }
            if (settle > 0) Wait(settle); // bırakma işlenene kadar imleç yerinde kalsın
        }

        public void Drag(Point from, Point to)
        {
            DevLog.Write("Oyun", "Sürükle: " + from + " -> " + to);
            int startPlan = plan;
            while (!DragOnce(from, to)) { EnsureCanSend(); plan = startPlan; }
        }

        /// <summary>Sürükleme sürerken oyun arkaya düşerse düğme hemen bırakılır ve false döner (PauseLog verilmişse).</summary>
        bool DragOnce(Point from, Point to)
        {
            int before = Pauses;
            Move(from);
            Wait(60);
            EnsureCanSend();
            if (before != Pauses) Move(from);
            CheckPlan();
            Mouse(0x2);
            try
            {
                Wait(100);
                for (int i = 1; i <= 5; i++)
                {
                    if (PauseLog != null && !InFront) return false;
                    Move(new Point(from.X + (to.X - from.X) * i / 5, from.Y + (to.Y - from.Y) * i / 5));
                    Wait(20);
                }
                Wait(80);
                return PauseLog == null || InFront;
            }
            finally { Mouse(0x4); }
        }

        /// <summary>Bu oyun penceresini öne alır.</summary>
        public void Focus() { BringToFront(Window); }

        /// <summary>İmleci noktaya götürüp bekletir (ipucu kutusu için).</summary>
        public void Hover(Point p, int ms)
        {
            Move(p);
            Wait(ms);
        }

        /// <summary>İmleci yuva vurgusu ve ipucu penceresi karşılaştırmayı bozmasın diye boş bir noktaya çeker.</summary>
        public void Park()
        {
            var size = Client().Size;
            Move(new Point(size.Width / 2, size.Height / 5));
        }

        public void Move(Point p)
        {
            EnsureCanSend();
            var client = Client();
            var screen = SystemInformation.VirtualScreen;
            int x = client.X + p.X - screen.X, y = client.Y + p.Y - screen.Y;
            Send(new INPUT
            {
                type = 0,
                u = new InputUnion
                {
                    mi = new MOUSEINPUT
                    {
                        dx = (int)((x * 65535L + screen.Width / 2) / (screen.Width - 1)),
                        dy = (int)((y * 65535L + screen.Height / 2) / (screen.Height - 1)),
                        dwFlags = 0x1 | 0x8000 | 0x4000
                    }
                }
            });
        }

        static void Mouse(uint flags)
        {
            Send(new INPUT { type = 0, u = new InputUnion { mi = new MOUSEINPUT { dwFlags = flags } } });
        }

        static void Send(INPUT input)
        {
            if (SendInput(1, new[] { input }, Marshal.SizeOf(typeof(INPUT))) != 1)
            {
                int code = Marshal.GetLastWin32Error();
                DevLog.Write("Oyun", "SendInput BAŞARISIZ: win32hata=" + code + " (5=erişim reddedildi: oyun yönetici olarak çalışıyor olabilir, UIPI engeli)");
                throw new Win32Exception(code, "Girdi gönderilemedi. Uygulamayı yönetici olarak çalıştırmayı deneyin.");
            }
        }

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT point);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public InputUnion u; }

        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint count, INPUT[] inputs, int size);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hWnd, ref Point point);
    }

    /// <summary>Görev çalışırken kullanıcının gerçek (enjekte edilmemiş) fare/klavye hareketini yakalar.</summary>
    public sealed class UserInputWatcher : IDisposable
    {
        readonly HookProc proc;
        readonly IntPtr mouse, keyboard;
        readonly Action onUserInput;

        public UserInputWatcher(Action onUserInput)
        {
            this.onUserInput = onUserInput;
            proc = Hook;
            IntPtr module = GetModuleHandle(null);
            keyboard = SetWindowsHookEx(13, proc, module, 0);
            mouse = SetWindowsHookEx(14, proc, module, 0);
        }

        IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                bool isKeyboard = wParam.ToInt32() < 0x200;
                // flags alanı: KBDLLHOOKSTRUCT'ta 8., MSLLHOOKSTRUCT'ta 12. bayt
                int flags = Marshal.ReadInt32(lParam, isKeyboard ? 8 : 12);
                bool injected = (flags & (isKeyboard ? 0x10 : 0x1)) != 0;
                bool keyRelease = isKeyboard && (flags & 0x80) != 0;
                if (!injected && !keyRelease) onUserInput();
            }
            return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        public void Dispose()
        {
            UnhookWindowsHookEx(mouse);
            UnhookWindowsHookEx(keyboard);
        }

        delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint threadId);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    }
}
