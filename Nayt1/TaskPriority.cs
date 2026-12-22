namespace Nayt1
{
    /// <summary>
    /// Priority level for tasks.
    /// </summary>
    public enum TaskPriority
    {
        /// <summary>High priority - runs before other tasks.</summary>
        High,
        /// <summary>Normal priority - standard execution order.</summary>
        Normal,
        /// <summary>Low priority - runs after other tasks.</summary>
        Low
    }
}