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

        public Bitmap Capture()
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
        public Bitmap Capture(Rectangle region)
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
            if (cancel.WaitHandle.WaitOne(ms)) cancel.ThrowIfCancellationRequested();
        }

        void EnsureCanSend()
        {
            cancel.ThrowIfCancellationRequested();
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
            EnsureCanSend();
            ushort scan = (ushort)MapVirtualKey((uint)key, 0);
            DevLog.Write("Oyun", "Tuş basılıyor: " + key + " tarama kodu=0x" + scan.ToString("X2") + " süre=" + ms + " ms");
            Send(new INPUT { type = 1, u = new InputUnion { ki = new KEYBDINPUT { wScan = scan, dwFlags = 0x8 } } });
            try { Wait(ms); }
            finally { Send(new INPUT { type = 1, u = new InputUnion { ki = new KEYBDINPUT { wScan = scan, dwFlags = 0x8 | 0x2 } } }); }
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
            EnsureCanSend();
            Mouse(down);
            try { Wait(hold); }
            finally { Mouse(up); }
            if (settle > 0) Wait(settle); // bırakma işlenene kadar imleç yerinde kalsın
        }

        public void Drag(Point from, Point to)
        {
            DevLog.Write("Oyun", "Sürükle: " + from + " -> " + to);
            Move(from);
            Wait(60);
            EnsureCanSend();
            Mouse(0x2);
            try
            {
                Wait(100);
                for (int i = 1; i <= 5; i++)
                {
                    Move(new Point(from.X + (to.X - from.X) * i / 5, from.Y + (to.Y - from.Y) * i / 5));
                    Wait(20);
                }
                Wait(80);
            }
            finally { Mouse(0x4); }
        }

        /// <summary>Sol tuşu noktada basılı tutar (oyunda basılı tutarak yürüme: karakter imlecin yönüne gider). Bırakmak için <see cref="MouseUp"/>.</summary>
        public void MouseDown(Point p)
        {
            Move(p);
            Wait(40);
            EnsureCanSend();
            Mouse(0x2);
        }

        /// <summary>Basılı tutulan sol tuşu bırakır (güvenli: basılı değilse zararsız).</summary>
        public void MouseUp() { Mouse(0x4); }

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
