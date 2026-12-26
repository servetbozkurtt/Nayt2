using System;
using System.Collections.Generic;
using System.Drawing;

namespace Nayt1
{
    /// <summary>Oyun penceresi/iletişim kutusu arar ve son görüldüğü yeri hatırlar.</summary>
    public class WindowFinder
    {
        readonly Dictionary<string, Point> lastSeen = new Dictionary<string, Point>();

        /// <summary>
        /// Pencere/iletişim kutusu arama (tüm görevler için ortak). Sırayla: son görüldüğü yerin yakını, beklenen yerin dar
        /// bölgesi (<paramref name="hint"/>; ~0,1 sn), en son <paramref name="everywhere"/> ise geniş bölge (~2 sn; yalnızca gerekirse).
        /// </summary>
        public Match? Find(Bitmap frame, string window, Func<Size, double[], Rectangle> hint, bool everywhere, Rectangle? wide = null)
        {
            var scales = Finder.Scales(frame.Size);
            Match? match = null;
            Point at;
            if (lastSeen.TryGetValue(window, out at))
                match = Finder.Window(frame, window, scales, at);
            if (match == null)
                match = Finder.Window(frame, window, scales, null, hint(frame.Size, scales));
            if (match == null && everywhere)
                match = Finder.Window(frame, window, scales, null, wide);
            if (match != null) { lastSeen[window] = match.Value.At; UiSpace.Detected = match.Value.Scale; }
            return match;
        }
    }
}
