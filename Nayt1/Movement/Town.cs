using System;
using System.Drawing;
using System.IO;

namespace Nayt1
{
    /// <summary>
    /// Karakteri Town'a gönderir: ekranın sağ altındaki düğme sırasının ilki (ev simgesi). Düğme şablonla bulunur;
    /// gidildiği, haritadaki konumun sıçramasından anlaşılır (tıklamak yetmez: savaşta oyun reddedebilir).
    /// </summary>
    public class Town
    {
        const double Jump = 10; // birim; duran karakter bu kadar yer değiştirmez
        readonly Game game;
        readonly Action<string> log;
        readonly string folder;

        public Town(Game game, Action<string> log, string folder) { this.game = game; this.log = log; this.folder = folder; }

        /// <summary>Town düğmesinin ortası; ekranda yoksa null.</summary>
        public static Point? Button(Bitmap frame)
        {
            int w = Math.Min(frame.Width, frame.Width / 4), h = Math.Min(frame.Height, frame.Height / 8);
            var match = Finder.Window(frame, "town", Finder.Scales(frame.Size), null, new Rectangle(frame.Width - w, frame.Height - h, w, h));
            if (match == null) return null;
            using (var t = Finder.Template("town", match.Value.Scale))
                return new Point(match.Value.At.X + t.Width / 2, match.Value.At.Y + t.Height / 2);
        }

        public bool Go()
        {
            var walker = new Walker(game, log);
            var before = walker.Position();
            if (before == null) log("Konum okunamadı: Town'a gidildiği doğrulanamayacak.");
            for (int attempt = 1; attempt <= 4; attempt++)
            {
                Point? button = null;
                for (int look = 0; look < 4 && button == null; look++)
                {
                    // Oyun öne alınınca düğmenin üstünü örten Windows görev çubuğu çekilir.
                    if (look > 0) { game.Focus(); game.Wait(1000); }
                    using (var frame = game.Capture()) button = Button(frame);
                }
                if (button == null) { Fail("Town düğmesi görünmüyor (Windows görev çubuğu üstünü örtüyor olabilir)"); return false; }
                DevLog.Write("Town", "Düğmeye basılıyor " + button.Value + " (deneme " + attempt + "/4), konum=" + before);
                game.Click(button.Value, 100);
                game.Park();
                if (before == null) { game.Wait(8000); log("Town düğmesine basıldı (doğrulanamadı)."); return true; }
                for (int i = 0; i < 16; i++)
                {
                    game.Wait(500);
                    Point? now;
                    using (var frame = game.Capture()) now = Hud.Position(frame); // yükleme ekranında null gelir, beklemeye devam
                    if (now == null || Walker.Distance(before.Value, now.Value) < Jump) continue;
                    log("Town atıldı: " + before.Value.X + "," + before.Value.Y + " -> " + now.Value.X + "," + now.Value.Y);
                    return true;
                }
                log("Town olmadı (deneme " + attempt + "/4): karakter savaşta olabilir.");
            }
            Fail("Town atılamadı");
            return false;
        }

        void Fail(string reason)
        {
            log(reason + " (debug_town.png).");
            try { using (var frame = game.Capture()) frame.Save(Path.Combine(folder, "debug_town.png"), System.Drawing.Imaging.ImageFormat.Png); }
            catch (Exception ex) { DevLog.Error("Town", ex); }
        }
    }
}
