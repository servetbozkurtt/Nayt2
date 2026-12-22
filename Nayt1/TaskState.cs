namespace Nayt1
{
    /// <summary>
    /// Task execution state.
    /// </summary>
    public enum TaskState
    {
        /// <summary>Task is waiting to start.</summary>
        Waiting,
        /// <summary>Task is currently running.</summary>
        Running,
        /// <summary>Task completed successfully.</summary>
        Completed,
        /// <summary>Task terminated with an error.</summary>
        Failed,
        /// <summary>Task was cancelled.</summary>
        Cancelled
    }
}