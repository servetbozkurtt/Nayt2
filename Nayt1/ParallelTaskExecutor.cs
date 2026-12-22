using System;
using System.Threading;
using System.Threading.Tasks;

namespace Nayt1
{
    /// <summary>
    /// Görevleri paralel olarak çalıştıran görev yöneticisi.
    /// </summary>
    public class ParallelTaskExecutor : ITaskManager
    {
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private TaskState _state = TaskState.Idle;
        private TaskResult? _result;
        private string _lastTaskId = "";
        private Task? _currentTask;

        /// <summary>
        /// Çalışan görev sayısını alır.
        /// </summary>
        public int HasRunningTasks => _currentTask?.Status == TaskStatus.Running ? 1 : 0;

        /// <summary>
        /// Görev durumunda değişiklik olduğunda tetiklenen olay.
        /// </summary>
        public event Action<string, TaskState>? TaskStateChanged;

        /// <summary>
        /// Görev tamamlandığında tetiklenen olay.
        /// </summary>
        public event Action<string, TaskResult>? TaskCompleted;

        /// <summary>
        /// Bir görev başlatır.
        /// </summary>
        /// <param name="task">Başlatılacak görev.</param>
        /// <param name="priority">Görev önceliği.</param>
        public void StartTask(TaskBase task, TaskPriority priority)
        {
            var taskId = $"task_{Guid.NewGuid():N}";
            _lastTaskId = taskId;

            _currentTask = Task.Factory.StartNew(() =>
            {
                try
                {
                    task.Start();
                    return task.Result;
                }
                catch (OperationCanceledException)
                {
                    return TaskResult.Cancelled;
                }
                catch (Exception ex)
                {
                    return new TaskResult(TaskState.Failed, ex.Message);
                }
            }, _cts.Token);
        }

        /// <summary>
        /// Tüm görevleri durdur.
        /// </summary>
        public void StopAll()
        {
            _cts.Cancel();
            _cts = new CancellationTokenSource();
            _state = TaskState.Idle;
            _result = null;
            _lastTaskId = "";
            _currentTask = null;
        }
    }
}