namespace Nayt1.Tasks
{
    /// <summary>
    /// Her otomomation görevi için ortak arabirim.
    /// Görev başlatma, duraklatma, durdurma ve durum bildirimlerini kapsar.
    /// </summary>
    public interface IAutomationTask
    {
        /// <summary>
        /// Görevi başlatır. Gövenli bir şekilde başlamak için önceki durum temizlenir.
        /// </summary>
        void Start();

        /// <summary>
        /// Görevi duraklatır. Duraklatma durumu korunur, Start ile devam edilebilir.
        /// </summary>
        void Pause();

        /// <summary>
        /// Görevi tamamen durdurur. Tüm kaynaklar serbest bırakılır ve durum sıfırlanır.
        /// </summary>
        void Stop();

        /// <summary>
        /// Görevin mevcut durumunu döndürür.
        /// </summary>
        TaskState State { get; }

        /// <summary>
        /// Görevden son sonuç (sonuç, hata vb.).
        /// </summary>
        TaskResult? Result { get; }

        /// <summary>
        /// Görevin description/adı. UI ve loglama için.
        /// </summary>
        string Description { get; }

        /// <summary>
        /// Görevin önceliği. TaskScheduler tarafından kullanılır.
        /// </summary>
        TaskPriority Priority { get; }
    }

    /// <summary>
    /// Görev durumu enum'ı.
    /// </summary>
    public enum TaskState
    {
        Idle,
        Running,
        Paused,
        Completed,
        Failed,
        Cancelled
    }

    /// <summary>
    /// Görev sonucu enum'ı.
    /// </summary>
    public enum TaskResult
    {
        Success,
        Failed,
        Cancelled,
        Timeout,
        NotApplicable
    }

    /// <summary>
    /// Görev önceliği enum'ı. TaskScheduler sıralaması için.
    /// </summary>
    public enum TaskPriority
    {
        Low,
        Normal,
        High,
        Critical
    }
}