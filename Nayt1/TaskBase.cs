using System;
using System.Threading;
using System.Threading.Tasks;

namespace Nayt1
{
    /// <summary>
    /// Otomation görevlerinin temel soyut sınıfı.
    /// </summary>
    public abstract class TaskBase
    {
        protected readonly Game game;
        protected Profile profile;
        protected Action<string> logger;
        protected CancellationTokenSource cts;
        protected TaskState state;
        protected TaskResult? result;
        protected string description;
        protected TaskPriority priority;

        protected TaskBase(Game game, Profile profile, Action<string> logger)
        {
            this.game = game;
            this.profile = profile;
            this.logger = logger;
            this.cts = new CancellationTokenSource();
            this.state = TaskState.Idle;
            this.priority = TaskPriority.Normal;
        }

        public string Description
        {
            get => description ?? GetType().Name;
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

        public TaskResult? Result
        {
            get => result;
            protected set => result = value;
        }

        /// <summary>
        /// Durum değiştiğinde tetiklenen olay.
        /// </summary>
        public event Action<TaskState, TaskResult?>? OnStateChanged;

        /// <summary>
        /// Görevi başlatır. Derlenmiş sınıflar RunAsync() çağrılır.
        /// </summary>
        public void Start()
        {
            if (state != TaskState.Idle) return;
            State = TaskState.Running;
            Result = null;
            try
            {
                Result = RunAsync(cts.Token).GetAwaiter().GetResult();
            }
            catch (OperationCanceledException)
            {
                State = TaskState.Cancelled;
                Result = TaskResult.Cancelled;
            }
            catch (Exception ex)
            {
                State = TaskState.Failed;
                Result = TaskResult.Failed;
                logger($"Görev hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Göreği duraklatır. cts.Token'ı yeniler, RunAsync bu token'ı kontrol eder.
        /// </summary>
        public void Pause()
        {
            cts.Cancel();
            cts = new CancellationTokenSource(); // Yeni token ile devam edilebilir
            State = TaskState.Paused;
        }

        /// <summary>
        /// Göreği tamamen durdurur. Tüm kaynaklar serbest bırakılır ve durum sıfırlanır.
        /// </summary>
        public void Stop()
        {
            cts.Cancel();
            cts = new CancellationTokenSource();
            State = TaskState.Idle;
            Result = TaskResult.Cancelled;
            Dispose(true);
        }

        /// <summary>
        /// Görev mantığı. Alt sınıfler override eder.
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
}