namespace Nayt1;

using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

/// <summary>
> Zamanlayıcı ve görev yönetimi. Form1'in monitor timeri ve start/stop
> döngüsünü kapsar. Görevler TaskContext üzerinden çalıştırılır.
> </summary>
public class TaskScheduler
{
    readonly Form1 _form;
    readonly System.Windows.Forms.Timer _monitor;
    CancellationTokenSource _running;

    /// <summary>Şu an çalışan görev veya null.</summary>
    public bool IsRunning => _running != null && !_running.IsCancellationRequested;

    public TaskScheduler(Form1 form)
    {
        _form = form ?? throw new ArgumentNullException(nameof(form));
        _monitor = new System.Windows.Forms.Timer { Interval = 200 };
        _monitor.Tick += OnMonitorTick;
    }

    void OnMonitorTick(object sender, EventArgs e)
    {
        _form?.Watch(_monitor, EventArgs.Empty);
    }

    /// <summary>Görevi başlat (Form1'in Start metodu benzeri).</summary>
    public async Task StartAsync(string name, Func<Game, Task> work)
    {
        if (_running != null) { _form?.Log("Başka bir görev çalışıyor."); return; }

        var window = Game.Find(_form.profile.ProcessName);
        if (window == IntPtr.Zero) { _form?.Log("Oyun bulunamadı. Önce 'Oyunu bağla'."); return; }

        var source = _running = new CancellationTokenSource();
        try
        {
            _form?.Log(name + " başladı.");
            if (_form.Game.Foreground != window && !_form.Game.Focus(window)) throw new InvalidOperationException("Oyun öne getirilemedi.");
            await Task.Delay(700, source.Token);
            using (new UserInputWatcher(() => Stop("Fare/klavye kullanıldı, görev durdu.")))
                await Task.Run(() => work(_form.Game), source.Token);
            _form?.Log(name + " bitti.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _form?.Log(name + " durdu: " + ex.Message); }
        finally
        {
            _running = null;
            source?.Dispose();
        }
    }

    /// <summary>Görevi durdur.</summary>
    public void Stop(string reason)
    {
        if (_running == null || _running.IsCancellationRequested) return;
        _running.Cancel();
        _form?.Log(reason);
        if (reason == "Durduruldu.") _form?.auto.Checked = _form?.hammer.Checked = false;
    }

    /// <summary>Monitor timer'ı başlat.</summary>
    public void StartMonitor()
    {
        _monitor.Start();
    }

    /// <summary>Monitor timer'ı durdur.</summary>
    public void StopMonitor()
    {
        _monitor.Stop();
    }
}