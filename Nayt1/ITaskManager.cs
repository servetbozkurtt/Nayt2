namespace Nayt1
{
    /// <summary>
    /// Interface for managing multiple game tasks (StoreTask, DeathTask, etc.).
    /// </summary>
    public interface ITaskManager
    {
        /// <summary>
        /// Occurs when a task state changes.
        /// </summary>
        event EventHandler<TaskStateChangedEventArgs>? TaskStateChanged;

        /// <summary>
        /// Occurs when a task result is available.
        /// </summary>
        event EventHandler<TaskResultEventArgs>? TaskCompleted;

        /// <summary>
        /// Gets the current state of a task by its identifier.
        /// </summary>
        /// <param name="taskId">The task identifier.</param>
        /// <returns>The current task state, or null if not found.</returns>
        TaskState? GetTaskState(string taskId);

        /// <summary>
        /// Gets the result of a completed task.
        /// </summary>
        /// <param name="taskId">The task identifier.</param>
        /// <returns>The task result, or null if not yet completed.</returns>
        TaskResult? GetTaskResult(string taskId);

        /// <summary>
        /// Starts a task with the specified priority.
        /// </summary>
        /// <param name="task">The task to start.</param>
        /// <param name="priority">The task priority.</param>
        /// <param name="cancellationToken">Shared cancellation token source.</param>
        /// <returns>The task identifier.</returns>
        string StartTask(TaskBase task, TaskPriority priority, CancellationTokenSource? cancellationToken = null);

        /// <summary>
        /// Stops all running tasks.
        /// </summary>
        void StopAll();

        /// <summary>
        /// Stops a specific task.
        /// </summary>
        /// <param name="taskId">The task identifier.</param>
        void StopTask(string taskId);

        /// <summary>
        /// Gets whether any task is currently running.
        /// </summary>
        bool HasRunningTasks { get; }

        /// <summary>
        /// Gets all task states.
        /// </summary>
        IReadOnlyDictionary<string, TaskState> AllTaskStates { get; }

        /// <summary>
        /// Gets all task results that have completed.
        /// </summary>
        IReadOnlyDictionary<string, TaskResult> AllTaskResults { get; }
    }

    /// <summary>
    /// Event arguments for task state changes.
    /// </summary>
    public class TaskStateChangedEventArgs : EventArgs
    {
        /// <summary>
        /// Gets the task identifier.
        /// </summary>
        public string TaskId { get; }

        /// <summary>
        /// Gets the new task state.
        /// </summary>
        public TaskState NewState { get; }

        /// <summary>
        /// Creates new event args.
        /// </summary>
        /// <param name="taskId">The task identifier.</param>
        /// <param name="newState">The new task state.</param>
        public TaskStateChangedEventArgs(string taskId, TaskState newState)
        {
            TaskId = taskId;
            NewState = newState;
        }
    }

    /// <summary>
    /// Event arguments for task completion.
    /// </summary>
    public class TaskResultEventArgs : EventArgs
    {
        /// <summary>
        /// Gets the task identifier.
        /// </summary>
        public string TaskId { get; }

        /// <summary>
        /// Gets the task result.
        /// </summary>
        public TaskResult Result { get; }

        /// <summary>
        /// Creates new event args.
        /// </summary>
        /// <param name="taskId">The task identifier.</param>
        /// <param name="result">The task result.</param>
        public TaskResultEventArgs(string taskId, TaskResult result)
        {
            TaskId = taskId;
            Result = result;
        }
    }
}