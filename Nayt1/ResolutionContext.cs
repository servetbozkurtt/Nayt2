using System.Drawing;

namespace Nayt1
{
    /// <summary>
    /// Tüm çözünürlük bağımsız ölçekleme işlemleri tek merkezden yönetilir.
    /// Taban çözünürlük 1920x1080'dır. Çalışma anındaki oyun penceresi boyutuna göre
    /// ScaleX / ScaleY faktörleri hesaplanır ve sabit koordinatlar buna göre ölçeklenir.
    /// </summary>
    public static class ResolutionContext
    {
        public static readonly Size BaseResolution = new Size(1920, 1080);

        public static Size Current { get; private set; } = BaseResolution;
        public static float ScaleX { get; private set; } = 1f;
        public static float ScaleY { get; private set; } = 1f;

        public static void Update(Size currentSize)
        {
            Current = currentSize;
            ScaleX = currentSize.Width / (float)BaseResolution.Width;
            ScaleY = currentSize.Height / (float)BaseResolution.Height;
        }

        public static Point Scale(Point p) =>
            new Point((int)(p.X * ScaleX), (int)(p.Y * ScaleY));

        public static Rectangle Scale(Rectangle r) =>
            new Rectangle(
                (int)(r.X * ScaleX),
                (int)(r.Y * ScaleY),
                (int)(r.Width * ScaleX),
                (int)(r.Height * ScaleY));

        public static Size Scale(Size s) =>
            new Size((int)(s.Width * ScaleX), (int)(s.Height * ScaleY));
    }
}
