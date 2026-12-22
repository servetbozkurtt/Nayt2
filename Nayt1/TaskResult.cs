using System;

namespace Nayt1
{
    /// <summary>
    /// Görev sonucu sınıfı.
    /// </summary>
    public class TaskResult
    {
        /// <summary>
        /// Başarılı sonucun temsilcisi.
        /// </summary>
        public static readonly TaskResult Success = new TaskResult(TaskState.Completed, "Başarılı");

        /// <summary>
        /// İptal sonucun temsilcisi.
        /// </summary>
        public static readonly TaskResult Cancelled = new TaskResult(TaskState.Cancelled, "İptal edildi");

        /// <summary>
        /// Hata sonucun temsilcisi.
        /// </summary>
        public static readonly TaskResult Failed = new TaskResult(TaskState.Failed, "Hata");

        /// <summary>
        /// Creates a new TaskResult.
        /// </summary>
        /// <param name="state">Görev durumu.</param>
        /// <param name="message">Açıklama mesajı.</param>
        public TaskResult(TaskState state, string message) : this(state, message, null)
        {
        }

        /// <summary>
        /// Creates a new TaskResult.
        /// </summary>
        /// <param name="state">Görev durumu.</param>
        /// <param name="message">Açıklama mesajı.</param>
        /// <param name="exception">Oluşan hata (varsa).</param>
        public TaskResult(TaskState state, string message, Exception exception)
        {
            State = state;
            Message = message;
            Exception = exception;
            Succeeded = state == TaskState.Completed;
            IsFailed = state == TaskState.Failed;
            IsCancelled = state == TaskState.Cancelled;
        }

        /// <summary>
        /// Görev durumu.
        /// </summary>
        public TaskState State { get; }

        /// <summary>
        /// Açıklama mesajı.
        /// </summary>
        public string Message { get; }

        /// <summary>
        /// Oluşan hata (varsa).
        /// </summary>
        public Exception Exception { get; }

        /// <summary>
        /// Başarılı mı?
        /// </summary>
        public bool Succeeded { get; }

        /// <summary>
        /// Hata mı?
        /// </summary>
        public bool IsFailed { get; }

        /// <summary>
        /// İptal mi?
        /// </summary>
        public bool IsCancelled { get; }
    }
}
