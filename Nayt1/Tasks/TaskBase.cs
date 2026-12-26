using System;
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
        protected readonly WindowFinder windows = new WindowFinder();

        protected Action<string> log;
        protected CancellationTokenSource cts;
        TaskState state;

        protected TaskBase(Game game, Action<string> log)
        {
            this.game = game;
            this.log = log ?? (_ => { });
            this.cts = new CancellationTokenSource();
            this.state = TaskState.Idle;
        }

        /// <summary>
        /// Görev adı.
        /// </summary>
        public string Name { get; set; }

        public TaskResult Result { get; private set; }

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
            state = TaskState.Running;
            Result = null;
            try
            {
                Result = RunAsync(cts.Token).GetAwaiter().GetResult();
                state = Result?.State ?? TaskState.Completed;
            }
            catch (OperationCanceledException)
            {
                state = TaskState.Cancelled;
                Result = TaskResult.Cancelled;
            }
            catch (Exception ex)
            {
                state = TaskState.Failed;
                Result = new TaskResult(TaskState.Failed, ex.Message, ex);
                DevLog.Error("Görev", ex, Name);
                log($"Görev hatası: {ex.Message}");
            }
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
}
