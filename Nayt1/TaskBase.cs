using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace Nayt1
{
    /// <summary>
    /// Otomation görevlerinin temel soyut sınıfı.
    /// </summary>
    public abstract class TaskBase : IDisposable
    {
        protected readonly Game game;

        readonly Dictionary<string, Point> lastSeen = new Dictionary<string, Point>();

        /// <summary>
        /// Pencere/iletişim kutusu arama (tüm görevler için ortak). Sırayla: son görüldüğü yerin yakını, beklenen yerin dar
        /// bölgesi (<paramref name="hint"/>; ~0,1 sn), en son <paramref name="everywhere"/> ise geniş bölge (~2 sn; yalnızca gerekirse).
        /// </summary>
        protected Match? FindWindow(Bitmap frame, string window, Func<Size, double[], Rectangle> hint, bool everywhere, Rectangle? wide = null)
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
        protected Profile profile;
        protected Action<string> log;
        protected CancellationTokenSource cts;
        protected TaskState state;
        protected TaskResult result;
        protected string description;
        protected TaskPriority priority;

        protected TaskBase(Game game, Profile profile, Action<string> log)
        {
            this.game = game;
            this.profile = profile;
            this.log = log ?? (_ => { });
            this.cts = new CancellationTokenSource();
            this.state = TaskState.Idle;
            this.priority = TaskPriority.Normal;
        }

        protected TaskBase(Game game, Action<string> log) : this(game, null, log)
        {
        }

        /// <summary>
        /// Görev kimliği.
        /// </summary>
        public string Id { get; set; }

        /// <summary>
        /// Görev adı.
        /// </summary>
        public string Name { get; set; }

        public string Description
        {
            get => description ?? Name ?? GetType().Name;
            set => description = value;
        }

        public TaskPriority Priority
        {
            get => priority;
            set => priority = value;
        }

        public TaskState State
        {
            get => state;
            protected set
            {
                state = value;
                OnStateChanged?.Invoke(state, Result);
            }
        }

        public TaskResult Result
        {
            get => result;
            protected set => result = value;
        }

        /// <summary>
        /// Durum değiştiğinde tetiklenen olay.
        /// </summary>
        public event Action<TaskState, TaskResult> OnStateChanged;

        /// <summary>
        /// Görevi senkron olarak çalıştırır (geriye dönük uyumluluk için).
        /// Hata veya iptal durumunu çağırana istisna olarak bildirir.
        /// </summary>
        public void Run()
        {
            Start();
            if (Result == null) return;
            if (Result.IsCancelled) throw new OperationCanceledException();
            if (!Result.Succeeded)
            {
                if (Result.Exception != null) throw Result.Exception;
                throw new InvalidOperationException(Result.Message);
            }
        }

        /// <summary>
        /// Görevi başlatır. Alt sınıflarda RunAsync() çağrılır.
        /// </summary>
        public void Start()
        {
            if (state != TaskState.Idle) return;
            State = TaskState.Running;
            Result = null;
            try
            {
                Result = RunAsync(cts.Token).GetAwaiter().GetResult();
                State = Result?.State ?? TaskState.Completed;
            }
            catch (OperationCanceledException)
            {
                State = TaskState.Cancelled;
                Result = TaskResult.Cancelled;
            }
            catch (Exception ex)
            {
                State = TaskState.Failed;
                Result = new TaskResult(TaskState.Failed, ex.Message, ex);
                DevLog.Error("Görev", ex, Name);
                log($"Görev hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Görevi duraklatır. cts.Token'ı yeniler, RunAsync bu token'ı kontrol eder.
        /// </summary>
        public void Pause()
        {
            cts.Cancel();
            cts = new CancellationTokenSource(); // Yeni token ile devam edilebilir
            State = TaskState.Paused;
        }

        /// <summary>
        /// Görevi tamamen durdurur. Tüm kaynaklar serbest bırakılır ve durum sıfırlanır.
        /// </summary>
        public void Stop()
        {
            cts.Cancel();
            State = TaskState.Cancelled;
            Result = TaskResult.Cancelled;
        }

        /// <summary>
        /// Görev mantığı. Alt sınıflar override eder.
        /// </summary>
        protected abstract Task<TaskResult> RunAsync(CancellationToken cancellationToken);

        /// <summary>
        /// IDisposable implementation. Özel kaynakları serbest bırak.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        ~TaskBase() => Dispose(false);

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                cts?.Dispose();
                // Alt sınıflar Resource.Dispose() gibi ek temizlik yapabilir
            }
        }
    }

    /// <summary>
    /// Görev önceliği.
    /// </summary>
    public enum TaskPriority
    {
        Normal,
        High
    }
}
