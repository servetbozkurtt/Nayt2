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
        public TaskResult(TaskState state, string message)
        {
            State = state;
            Message = message;
            Succeeded = state == TaskState.Completed;
            Failed = state == TaskState.Failed;
            Cancelled = state == TaskState.Cancelled;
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
        /// Başarılı mı?
        /// </summary>
        public bool Succeeded { get; }

        /// <summary>
        /// Hata mı?
        /// </summary>
        public bool Failed { get; }

        /// <summary>
        /// İptal mi?
        /// </summary>
        public bool Cancelled { get; }
    }
}