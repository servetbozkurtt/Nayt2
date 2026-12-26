using System;
using System.Drawing;

namespace Nayt1
{
    /// <summary>
    /// Oyun arayüzünün ekran yerleşimi için tek merkez. Knight Online arayüzü çözünürlükle ölçeklenmez: pencere büyüyünce
    /// öğeler aynı piksel boyutunda kalır ve bir kenara/köşeye/merkeze "tutunur". Bu yüzden sabit koordinatlar
    /// (1920x1080 kaydına göre verilir) çapaya göre dönüştürülür; kare yüksekliğine orantılamak (örn. 1920x1200) yanlış olur.
    /// Arayüz ölçeği: profilde elle verilmişse o; yoksa bir pencere eşleştirmesinde (envanter, ölüm penceresi) bulunan ölçek;
    /// hiçbiri yoksa 1.
    /// </summary>
    public static class UiSpace
    {
        const double RefW = 1920, RefH = 1080;

        /// <summary>Şablon eşleştirmesinde son bulunan arayüz ölçeği (0 = henüz yok).</summary>
        public static double Detected;

        public static double Scale()
        {
            if (Finder.UiScale > 0) return Finder.UiScale;
            return Detected > 0 ? Detected : 1.0;
        }

        /// <summary>Sol üst köşeye tutunan öğe (HP çubuğu, seviye, konum yazısı...).</summary>
        public static Rectangle TopLeft(Size frame, Rectangle r)
        {
            double u = Scale();
            return Clip(frame, new Rectangle(Round(r.X * u), Round(r.Y * u), Round(r.Width * u), Round(r.Height * u)));
        }

        /// <summary>Üst ortaya tutunan öğe (hedef can çubuğu ve adı).</summary>
        public static Rectangle TopCenter(Size frame, Rectangle r)
        {
            double u = Scale();
            return Clip(frame, new Rectangle(Round(frame.Width / 2.0 + (r.X - RefW / 2) * u), Round(r.Y * u), Round(r.Width * u), Round(r.Height * u)));
        }

        /// <summary>Sol alta tutunan öğe (EXP yazısı, sohbet).</summary>
        public static Rectangle BottomLeft(Size frame, Rectangle r)
        {
            double u = Scale();
            return Clip(frame, new Rectangle(Round(r.X * u), Round(frame.Height - (RefH - r.Y) * u), Round(r.Width * u), Round(r.Height * u)));
        }

        static int Round(double v) { return (int)Math.Round(v); }

        static Rectangle Clip(Size frame, Rectangle r)
        {
            r.Intersect(new Rectangle(Point.Empty, frame));
            return r;
        }
    }
}
