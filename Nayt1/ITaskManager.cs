using System;

namespace Nayt1
{
    /// <summary>
    /// Görev yönetim arayüzü.
    /// </summary>
    public interface ITaskManager
    {
        /// <summary>
        /// Çalışan görev sayısı.
        /// </summary>
        int HasRunningTasks { get; }

        /// <summary>
        /// Görev durumunda değişiklik olduğunda tetiklenen olay.
        /// </summary>
        event Action<string, TaskState> TaskStateChanged;

        /// <summary>
        /// Görev tamamlandığında tetiklenen olay.
        /// </summary>
        event Action<string, TaskResult> TaskCompleted;

        /// <summary>
        /// Bir görev başlatır.
        /// </summary>
        /// <param name="task">Başlatılacak görev.</param>
        /// <param name="priority">Görev önceliği.</param>
        void StartTask(TaskBase task, TaskPriority priority);

        /// <summary>
        /// Tüm görevleri durdur.
        /// </summary>
        void StopAll();
    }

    /// <summary>
    /// Görev önceliği enum sınıfı.
    /// </summary>
    public enum TaskPriority
    {
        /// <summary>
        /// Normal öncelik.
        /// </summary>
        Normal,

        /// <summary>
        /// Yüksek öncelik.
        /// </summary>
        High
    }
}