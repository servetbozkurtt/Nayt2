using System;

namespace Nayt1
{
    /// <summary>Opaklık yeterince uzun süre kesintisiz yüksekse çanta doludur; yanıp sönme araya düşük değer sokar.</summary>
    public class FullBagDetector
    {
        DateTime? since;

        public bool Update(double opacity, DateTime now, double threshold, double seconds)
        {
            if (opacity < threshold) since = null;
            else if (since == null) since = now;
            return since != null && (now - since.Value).TotalSeconds >= seconds;
        }

        public void Reset() { since = null; }
    }
}
