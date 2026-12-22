namespace Nayt1
{
    /// <summary>
    /// Result of a task execution.
    /// </summary>
    public class TaskResult
    {
        /// <summary>
        /// Gets the state of the task.
        /// </summary>
        public TaskState State { get; }

        /// <summary>
        /// Gets a message describing the result.
        /// </summary>
        public string Message { get; }

        /// <summary>
        /// Gets the exception that caused the task to fail, or null if succeeded/cancelled.
        /// </summary>
        public Exception Exception { get; }

        /// <summary>
        /// Gets optional result data from the task.
        /// </summary>
        public object? Data { get; }

        /// <summary>
        /// Gets the duration of the task execution.
        /// </summary>
        public TimeSpan Duration { get; }

        /// <summary>
        /// Creates a new TaskResult.
        /// </summary>
        /// <param name="state">The task state.</param>
        /// <param name="message">A descriptive message.</param>
        /// <param name="exception">The exception, or null if none.</param>
        /// <param data">Optional result data.</param>
        public TaskResult(TaskState state, string message, Exception? exception = null, object? data = null)
        {
            State = state;
            Message = message;
            Exception = exception;
            Data = data;
            Duration = DateTime.Now - ((TaskResult?)null == null ? DateTime.MinValue : DateTime.MinValue);
            // Note: Duration is set externally when task completes
        }

        /// <summary>Gets a value indicating whether the task succeeded.</summary>
        public bool Succeeded => State == TaskState.Completed;

        /// <summary>Gets a value indicating whether the task failed.</summary>
        public bool Failed => State == TaskState.Failed;

        /// <summary>Gets a value indicating whether the task was cancelled.</summary>
        public bool Cancelled => State == TaskState.Cancelled;
    }
}