namespace Nayt1.Tasks
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Otomation görevlerinin temel soyut sınıfı.
    /// Ortak bağımlılıklar (Game, Profile, Logger) ve ortak lógica sağlar.
    /// </summary>
    public abstract class TaskBase : IAutomationTask, IDisposable
    {
        protected readonly Game game;
        protected readonly Profile profile;
        protected readonly Action<string> logger;
        protected readonly CancellationTokenSource cts;
        protected TaskState state;
        protected TaskResult? result;
        protected string description;
        protected TaskPriority priority;

        protected TaskBase(Game game, Profile profile, Action<string> logger)
        {
            this.game = game;
            this.profile = profile;
            this.logger = logger ?? (_ => { });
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
        /// Görevi başlatır. Derlenmiş sınıflarda Run() çağrılır.
        /// </summary>
        public void Start()
        {
            if (state != TaskState.Idle) return;
            State = TaskState.Running;
            Result = null;
            try
            {
                RunAsync().GetAwaiter().GetResult();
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
        /// Görevi duraklatır. cts.Token'ı yeniler, Run() bu token'ı kontrol eder.
        /// </summary>
        public void Pause()
        {
            cts.Cancel();
            cts = new CancellationTokenSource(); // Yeni token ile devam edilebilir
            State = TaskState.Paused;
        }

        /// <summary>
        /// Görevi tamamen durdurur ve kaynakları serbest bırakır.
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
        protected abstract Task RunAsync();

        /// <summary>
        /// IDisposable implementation. Özel kaynakları serbest bırak.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                cts?.Dispose();
                // Alt sınıflar Resource.Dispose() gibi ek temizlik yapabilir
            }
        }

        ~TaskBase() => Dispose(false);
    }
}