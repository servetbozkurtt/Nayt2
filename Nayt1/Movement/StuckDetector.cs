using System;
using System.Drawing;

namespace Nayt1
{
    /// <summary>Karakter uzun süre aynı yerdeyse ve EXP de artmıyorsa takılmıştır (yerinde canavar kesen karakterin EXP'si artar).</summary>
    public class StuckDetector
    {
        const double Still = 3; // birim; engele koşan karakter bu kadar titrer
        Point? anchor;
        double? lastExp;
        DateTime since;

        /// <summary>Okunamayan değer null verilir; konum hiç okunmadıysa takılmış sayılmaz.</summary>
        public bool Update(Point? position, double? exp, DateTime now, double seconds)
        {
            bool moved = position != null && (anchor == null || Walker.Distance(anchor.Value, position.Value) >= Still);
            bool earned = exp != null && lastExp != null && exp != lastExp;
            if (exp != null) lastExp = exp;
            if (moved) anchor = position;
            if (moved || earned) since = now;
            return anchor != null && (now - since).TotalSeconds >= seconds;
        }

        public void Reset() { anchor = null; lastExp = null; }
    }
}
