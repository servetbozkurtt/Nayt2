namespace Nayt1.Modules;

using System.Threading.Tasks;

/// <summary>
> Ortak özellikleri (log, profile, game referansları) içeren görev temel sınıfı.
> Tüm modüler görevler bu sınıfta türetilir.
> </summary>
public abstract class TaskBase : IAutomationTask
{
    protected readonly Action<string> Log;
    protected readonly Profile Profile;
    protected readonly Game Game;
    protected readonly TaskContext Context;

    protected TaskBase(TaskContext context, Profile profile, Action<string> log)
    {
        Context = context ?? throw new ArgumentNullException(nameof(context));
        Profile = profile ?? throw new ArgumentNullException(nameof(profile));
        Log = log ?? throw new ArgumentNullException(nameof(log));
        Game = context.Game;
    }

    /// <summary>Görevın tanıtıcı adı. Alt sınıflar tarafından uygulanmalıdır.</summary>
    public abstract string Name { get; }

    /// <summary>Görevi iptalToken ile eşinkron olarak çalıştırır. Alt sınıflar tarafından uygulanmalıdır.</summary>
    public abstract Task RunAsync(CancellationToken token);
}