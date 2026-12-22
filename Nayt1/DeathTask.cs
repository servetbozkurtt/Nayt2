using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;

namespace Nayt1
{
    /// <summary>
    /// Task that manages the death loop - killing monsters until a target level/exp is reached.
    /// </summary>
    public class DeathTask : TaskBase
    {
        static readonly Point Message = new Point(812, 476), Confirm = new Point(958, 645);

        readonly Game game;
        readonly int level; // başlangıç seviyesi (kullanıcı girer)
        readonly Progress target;
        readonly double loss;
        readonly Action<string> log;

        /// <summary>
        /// Creates a new DeathTask.
        /// </summary>
        /// <param name="game">The game window.</param>
        /// <param name="level">Starting level.</param>
        /// <param name="target">Target progress.</param>
        /// <param name="loss">EXP loss per death.</param>
        /// <param name="log">Logging action.</param>
        public DeathTask(Game game, int level, Progress target, double loss, Action<string> log)
        {
            var id = $"DeathTask_{Guid.NewGuid():N}";
            Id = id;
            Name = "Death Task";
            Priority = TaskPriority.High;

            this.game = game;
            this.level = level;
            this.target = target;
            this.loss = loss;
            this.log = log;
        }

        /// <summary>
        /// Runs the death task asynchronously.
        /// </summary>
        /// <param name="cancellationToken">Token to monitor for cancellation.</param>
        /// <returns>A task result.</returns>
        protected override async Task<TaskResult> RunAsync(CancellationToken cancellationToken)
        {
            try
            {
                log("Death task started.");

                var now = new Progress { Level = ReadLevel() ?? level, Exp = ReadExp() };
                int expected = Progress.Deaths(now, target, loss);
                if (expected == 0)
                {
                    log("Zaten hedefte: " + now);
                    return new TaskResult(TaskState.Completed, "Zaten hedef seviyede.");
                }

                // Tahminin biraz üstünde kesin sınır: seviye geçişlerinde yüzde tam tutmaz.
                int limit = expected + (now.Level - target.Level) + 2;
                log($"Şu an {now}, hedef {target}: yaklaşık {expected} ölüm.");

                for (int deaths = 1; deaths <= limit; deaths++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (DeathMessage() == null) Die();
                    Progress after = ReadAfterDeath(now);
                    double lost = now.Total - after.Total;
                    log($"{deaths}. ölüm: {after} (kayıp %{lost.ToString("0.00")})");

                    Respawn();
                    if (after.Total <= target.Total)
                    {
                        log($"Hedefe ulaşıldı: {after}");
                        return new TaskResult(TaskState.Completed, $"Hedefe ulaşıldı: {after}");
                    }

                    if (after.Level == now.Level && lost > loss * 1.5)
                        throw new InvalidOperationException("Kayıp beklenenden yüksek (premium seçimini kontrol edin).");
                    now = after;
                }
                throw new InvalidOperationException($"Ölüm sınırına ({limit}) ulaşıldı, hedefe inilemedi.");
            }
            catch (OperationCanceledException)
            {
                log("Death task cancelled.");
                return new TaskResult(TaskState.Cancelled, "Death task iptal edildi.");
            }
            catch (Exception ex)
            {
                log($"Death task error: {ex.Message}");
                return new TaskResult(TaskState.Failed, $"Death task hatası: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Reads the current level from the screen.
        /// </summary>
        /// <returns>The level, or null if unreadable.</returns>
        public int? ReadLevel()
        {
            using (var frame = game.Capture()) return Hud.Level(frame);
        }

        /// <summary>
        /// Reads the EXP from the screen.
        /// </summary>
        /// <returns>The EXP percentage.</returns>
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

        /// <summary>
        /// Attacks the current target.
        /// </summary>
        void Die()
        {
            Attack();
            for (int i = 1; i <= 120; i++)
            {
                game.Wait(500);
                if (DeathMessage() != null) return;
                if (i == 50) Attack();
            }
            throw new InvalidOperationException("60 saniyede ölünmedi.");
        }

        /// <summary>
        /// Selects and attacks a target monster.
        /// </summary>
        void Attack()
        {
            string target = SelectTarget(Preferred) ?? SelectTarget(Fallback);
            if (DeathMessage() != null) return;
            if (target == null)
                throw new InvalidOperationException("Burning Skeleton veya Skeleton Champion hedeflenemedi; saldırılmadı.");
            log($"Hedef: {target}");
            game.Press(Keys.R);
        }

        /// <summary>
        /// Selects a target by name.
        /// </summary>
        /// <param names>Monster names to try.</param>
        /// <returns>The selected target name, or null.</returns>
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

        /// <summary>
        /// Reads progress after a death.
        /// </summary>
        /// <param name="before">Progress before death.</param>
        /// <returns>Progress after death.</returns>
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

        /// <summary>
        /// Checks if a death message is on screen.
        /// </summary>
        /// <returns>The death message match, or null.</returns>
        Match? DeathMessage()
        {
            using (var frame = game.Capture())
            {
                var middle = new Rectangle(frame.Width / 4, frame.Height / 5, frame.Width / 2, frame.Height * 3 / 5);
                return Finder.Window(frame, "death", Finder.Scales(frame.Size), null, middle);
            }
        }

        /// <summary>
        /// Respawns after death.
        /// </summary>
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

        // Preferred and fallback monster names
        static readonly string[] Preferred = { "Burning Skeleton" };
        static readonly string[] Fallback = { "Burning Skeleton", "Skeleton Champion" };
    }
}