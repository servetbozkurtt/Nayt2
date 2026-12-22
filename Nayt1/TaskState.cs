namespace Nayt1
{
    /// <summary>
    /// Görev durumu enum sınıfı.
    /// </summary>
    public enum TaskState
    {
        /// <summary>
        /// Görev durdurulmadı ve çalışmıyor.
        /// </summary>
        Idle,

        /// <summary>
        /// Görev çalışıyor.
        /// </summary>
        Running,

        /// <summary>
        /// Görev duraklatıldı.
        /// </summary>
        Paused,

        /// <summary>
        /// Görev başarılı bir şekilde tamamlandı.
        /// </summary>
        Completed,

        /// <summary>
        /// Görev başarısız oldu.
        /// </summary>
        Failed,

        /// <summary>
        /// Görev iptal edildi.
        /// </summary>
        Cancelled
    }
}