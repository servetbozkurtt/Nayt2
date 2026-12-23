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

        public Rectangle Client()
        {
            RECT r;
            var origin = Point.Empty;
            if (!GetClientRect(Window, out r) || !ClientToScreen(Window, ref origin))
                throw new InvalidOperationException("Oyun penceresi bulunamıyor.");
            if (r.Right == 0 || r.Bottom == 0) throw new InvalidOperationException("Oyun penceresi küçültülmüş.");
            return new Rectangle(origin, new Size(r.Right, r.Bottom));
        }

        public Bitmap Capture()
        {
            var client = Client();
            var bmp = new Bitmap(client.Width, client.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
                g.CopyFromScreen(client.Location, Point.Empty, client.Size);
            return bmp;
        }

        public void Wait(int ms)
        {
            if (cancel.WaitHandle.WaitOne(ms)) cancel.ThrowIfCancellationRequested();
        }

        void EnsureCanSend()
        {
            cancel.ThrowIfCancellationRequested();
            if (GetForegroundWindow() != Window)
                throw new InvalidOperationException("Oyun öndeki pencere değil; girdi gönderilmedi.");
        }

        public void Press(Keys key)
        {
            EnsureCanSend();
            ushort scan = (ushort)MapVirtualKey((uint)key, 0);
            Send(new INPUT { type = 1, u = new InputUnion { ki = new KEYBDINPUT { wScan = scan, dwFlags = 0x8 } } });
            try { Thread.Sleep(60); }
            finally { Send(new INPUT { type = 1, u = new InputUnion { ki = new KEYBDINPUT { wScan = scan, dwFlags = 0x8 | 0x2 } } }); }
        }

        public void Hold(Keys key, int ms)
        {
            EnsureCanSend();
            ushort scan = (ushort)MapVirtualKey((uint)key, 0);
            Send(new INPUT { type = 1, u = new InputUnion { ki = new KEYBDINPUT { wScan = scan, dwFlags = 0x8 } } });
            try { Wait(ms); }
            finally { Send(new INPUT { type = 1, u = new InputUnion { ki = new KEYBDINPUT { wScan = scan, dwFlags = 0x8 | 0x2 } } }); }
        }

        public void Click(Point p) { Button(p, 0x2, 0x4); }

        public void RightClick(Point p) { Button(p, 0x8, 0x10); }

        void Button(Point p, uint down, uint up)
        {
            Move(p);
            Wait(50);
            EnsureCanSend();
            Mouse(down);
            try { Thread.Sleep(60); }
            finally { Mouse(up); }
        }

        public void Drag(Point from, Point to)
        {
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

        /// <summary>İmleci yuva vurgusu ve ipucu penceresi karşılaştırmayı bozmasın diye boş bir noktaya çeker.</summary>
        public void Park()
        {
            var size = Client().Size;
            Move(new Point(size.Width / 2, size.Height / 5));
        }

        void Move(Point p)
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
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Girdi gönderilemedi. Uygulamayı yönetici olarak çalıştırmayı deneyin.");
        }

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
