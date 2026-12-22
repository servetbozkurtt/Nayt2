using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nayt1
{
    public struct Progress
    {
        public int Level;
        public double Exp;

        /// <summary>Seviye ve yüzdeyi tek eksende toplar: Lv54 %50 = 5450.</summary>
        public double Total { get { return Level * 100 + Exp; } }

        public override string ToString() { return "Lv" + Level + " %" + Exp.ToString("0.00"); }

        /// <summary>
        /// Ölümden sonra okunan yüzdeye göre yeni durum. Yüzde büyük ölçüde yükseldiyse seviye düşmüştür;
        /// az yükseldiyse beklenmedik bir şey vardır.
        /// </summary>
        public Progress After(double exp)
        {
            if (exp < Exp) return new Progress { Level = Level, Exp = exp };
            if (exp - Exp < 50) throw new InvalidOperationException("EXP arttı; döngü durdu.");
            return new Progress { Level = Level - 1, Exp = exp };
        }

        /// <summary>Hedefe inmek için gereken ölüm sayısı; loss: ölüm başına yüzde.</summary>
        public static int Deaths(Progress from, Progress to, double loss)
        {
            double need = from.Total - to.Total;
            return need <= 0 ? 0 : (int)Math.Ceiling(need / loss - 1e-9);
        }
    }

    /// <summary>
    /// Hedef seviye/yüzdeye inene kadar ölür. EXP kaybı geri alınamadığı için her adımda ekranı
    /// yeniden okur; okuyamazsa veya beklenmedik bir değişim görürse durur.
    /// </summary>
    public class DeathTask
    {
        // Ölüm penceresi (tests/fixtures/4.mp4): yazının yeri ve Confirm butonu.
        static readonly Point Message = new Point(812, 476), Confirm = new Point(958, 645);

        readonly Game game;
        readonly int level; // başlangıç seviyesi (kullanıcı girer)
        readonly Progress target;
        readonly double loss;
        readonly Action<string> log;

        public DeathTask(Game game, int level, Progress target, double loss, Action<string> log)
        {
            this.game = game;
            this.level = level;
            this.target = target;
            this.loss = loss;
            this.log = log;
        }

        /// <summary>Ekrandan okunan seviye; okunamazsa null.</summary>
        public int? ReadLevel()
        {
            using (var frame = game.Capture()) return Hud.Level(frame);
        }

        /// <summary>Ekrandaki EXP yüzdesi.</summary>
        public double ReadExp()
        {
            for (int i = 0; i < 10; i++)
            {
                using (var frame = game.Capture())
                {
                    double? exp = Hud.Exp(frame);
                    if (exp != null) return exp.Value;
                }
                game.Wait(300);
            }
            throw new InvalidOperationException("EXP okunamadı.");
        }

        public void Run()
        {
            var now = new Progress { Level = ReadLevel() ?? level, Exp = ReadExp() };
            int expected = Progress.Deaths(now, target, loss);
            if (expected == 0) { log("Zaten hedefte: " + now); return; }
            // Tahminin biraz üstünde kesin sınır: seviye geçişlerinde yüzde tam tutmaz.
            int limit = expected + (now.Level - target.Level) + 2;
            log("Şu an " + now + ", hedef " + target + ": yaklaşık " + expected + " ölüm.");

            for (int deaths = 1; deaths <= limit; deaths++)
            {
                if (DeathMessage() == null) Die();
                Progress after = ReadAfterDeath(now);
                double lost = now.Total - after.Total;
                log(deaths + ". ölüm: " + after + " (kayıp %" + lost.ToString("0.00") + ")");

                Respawn();
                if (after.Total <= target.Total) { log("Hedefe ulaşıldı: " + after); return; }

                if (after.Level == now.Level && lost > loss * 1.5)
                    throw new InvalidOperationException("Kayıp beklenenden yüksek (premium seçimini kontrol edin).");
                now = after;
            }
            throw new InvalidOperationException("Ölüm sınırına (" + limit + ") ulaşıldı, hedefe inilemedi.");
        }

        // Sırayla: önce yalnızca Burning Skeleton, bulunamazsa Skeleton Champion da kabul.
        static readonly string[] Preferred = { "Burning Skeleton" };
        static readonly string[] Fallback = { "Burning Skeleton", "Skeleton Champion" };

        void Die()
        {
            // R ona koşup saldırır; aç/kapa olduğu için hedef başına bir kez basılır.
            Attack();
            for (int i = 1; i <= 120; i++)
            {
                game.Wait(500);
                if (DeathMessage() != null) return;
                if (i == 50) Attack();
            }
            throw new InvalidOperationException("60 saniyede ölünmedi.");
        }

        void Attack()
        {
            string target = SelectTarget(Preferred) ?? SelectTarget(Fallback);
            if (DeathMessage() != null) return;
            if (target == null)
                throw new InvalidOperationException("Burning Skeleton veya Skeleton Champion hedeflenemedi; saldırılmadı.");
            log("Hedef: " + target);
            game.Press(Keys.R);
        }

        /// <summary>Z ile en yakını seçer; etiketi görünmüyorsa biraz dönüp yeniden dener.</summary>
        string SelectTarget(string[] names)
        {
            for (int turn = 0; turn < 8; turn++)
            {
                game.Press(Keys.Z);
                game.Wait(400);
                using (var frame = game.Capture())
                    foreach (var name in names)
                        if (Hud.IsTargeted(frame, name)) return name;
                game.Hold(Keys.D, 400);
            }
            return null;
        }

        Progress ReadAfterDeath(Progress before)
        {
            for (int i = 0; i < 10; i++)
            {
                game.Wait(500);
                double exp = ReadExp();
                if (Math.Abs(exp - before.Exp) <= 0.001) continue;
                Progress after = before.After(exp);
                after.Level = ReadLevel() ?? after.Level;
                return after;
            }
            throw new InvalidOperationException("Ölümden sonra EXP değişmedi.");
        }

        Match? DeathMessage()
        {
            using (var frame = game.Capture())
            {
                var middle = new Rectangle(frame.Width / 4, frame.Height / 5, frame.Width / 2, frame.Height * 3 / 5);
                return Finder.Window(frame, "death", Finder.Scales(frame.Size), null, middle);
            }
        }

        void Respawn()
        {
            var message = DeathMessage();
            if (message == null) throw new InvalidOperationException("Ölüm penceresi bulunamadı.");
            game.Click(Layout.Map(Confirm, Message, message.Value));
            game.Park();
            for (int i = 0; i < 20; i++)
            {
                game.Wait(500);
                if (DeathMessage() == null)
                {
                    game.Wait(4000); // Raon Camp yüklenmesi
                    return;
                }
            }
            throw new InvalidOperationException("Ölüm penceresi kapanmadı.");
        }
    }
}
