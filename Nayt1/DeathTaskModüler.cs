namespace Nayt1.Modules;

using System.Drawing;
using Nayt1;

/// <summary>
> Ölüm/Görev başarısız durumunu yönet. IAutomationTask implement eder.
> TaskBase ile log, profile ve game referansları sağlanır.
> </summary>
public class DeathTaskModüler : TaskBase
{
    readonly Profile _profile;
    double _loss;

    public DeathTaskModüler(TaskContext context, Profile profile, Action<string> log)
        : base(context, profile, log)
    {
        _profile = profile;
        _loss = 1.0; // default loss
    }

    public override string Name => "Ölüm Döngüsü";

    public override async Task RunAsync(CancellationToken token)
    {
        var now = new Progress { Level = ReadLevel() ?? 0, Exp = ReadExp() };
        int expected = Progress.Deaths(now, new Progress { Level = _profile.Level, Exp = 0.0 }, _loss);
        if (expected == 0) { Log("Zaten hedefte: " + now); return; }

        int limit = expected + 2;
        Log($"Şu an {now}, hedef: yaklaşık {expected} ölüm.");

        for (int deaths = 1; deaths <= limit; deaths++)
        {
            if (DeathMessage() == null) Die();
            Progress after = ReadAfterDeath(now);
            double lost = now.Total - after.Total;
            Log($"{deaths}. ölüm: {after} (kayıp %" + lost.ToString("0.00") + ")");

            Respawn();
            if (after.Total <= 0) { Log("Hedefe ulaşıldı: " + after); return; }

            if (after.Level == now.Level && lost > _loss * 1.5)
                throw new InvalidOperationException("Kayıp beklenenden yüksek (premium seçimini kontrol edin).");
            now = after;
        }
        throw new InvalidOperationException("Ölüm sınırına (" + limit + ") ulaşıldı, hedefe inilemedi.");
    }

    int? ReadLevel()
    {
        using (var frame = Game.Capture()) return Hud.Level(frame);
    }

    double ReadExp()
    {
        for (int i = 0; i < 10; i++)
        {
            using (var frame = Game.Capture())
            {
                double? exp = Hud.Exp(frame);
                if (exp != null) return exp.Value;
            }
            Game.Wait(300);
        }
        throw new InvalidOperationException("EXP okunamadı.");
    }

    void Die()
    {
        Attack();
        for (int i = 1; i <= 120; i++)
        {
            Game.Wait(500);
            if (DeathMessage() != null) return;
            if (i == 50) Attack();
        }
        throw new InvalidOperationException("60 saniyede ölünmedi.");
    }

    void Attack()
    {
        string target = SelectTarget(new[] { "Burning Skeleton" });
        if (target == null)
            throw new InvalidOperationException("Burning Skeleton hedeflenemedi; saldırılmadı.");
        Log("Hedef: " + target);
        Game.Press(Keys.R);
    }

    string SelectTarget(string[] names)
    {
        for (int turn = 0; turn < 8; turn++)
        {
            Game.Press(Keys.Z);
            Game.Wait(400);
            using (var frame = Game.Capture())
                foreach (var name in names)
                    if (Hud.IsTargeted(frame, name)) return name;
            Game.Hold(Keys.D, 400);
        }
        return null;
    }

    Progress ReadAfterDeath(Progress before)
    {
        for (int i = 0; i < 10; i++)
        {
            Game.Wait(500);
            double exp = ReadExp();
            if (Math.Abs(exp - before.Exp) <= 0.001) continue;
            var after = before.After(exp);
            after.Level = ReadLevel() ?? after.Level;
            return after;
        }
        throw new InvalidOperationException("Ölümden sonra EXP değişmedi.");
    }

    bool DeathMessage()
    {
        using (var frame = Game.Capture())
        {
            var middle = new Rectangle(frame.Width / 4, frame.Height / 5, frame.Width / 2, frame.Height * 3 / 5);
            return Finder.Window(frame, "death", Finder.Scales(frame.Size), null, middle) != null;
        }
    }

    void Respawn()
    {
        // DeathMessage kontrolü ve tıkla
        Game.Park();
        for (int i = 0; i < 20; i++)
        {
            Game.Wait(500);
            if (DeathMessage() == null)
            {
                Game.Wait(4000); // Raon Camp yüklenmesi
                return;
            }
        }
        throw new InvalidOperationException("Ölüm penceresi kapanmadı.");
    }
}