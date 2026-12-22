namespace Nayt1
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Executes multiple tasks in parallel or sequence, with shared cancellation and priority ordering.
    /// </summary>
    public class ParallelTaskExecutor : ITaskManager
    {
        // Shared cancellation token source for all tasks
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        // Task storage
        private readonly ConcurrentDictionary<string, TaskBase> _tasks = new();
        private readonly ConcurrentDictionary<string, TaskState> _states = new();
        private readonly ConcurrentDictionary<string, TaskResult> _results = new();

        // Synchronization
        private readonly object _lock = new();

        // Events
        public event EventHandler<TaskStateChangedEventArgs>? TaskStateChanged;
        public event EventHandler<TaskResultEventArgs>? TaskCompleted;

        /// <summary>
        /// Gets whether any task is currently running.
        /// </summary>
        public bool HasRunningTasks
        {
            get
            {
                lock (_lock)
                {
                    return _states.Values.Any(s => s == TaskState.Running);
                }
            }
        }

        /// <summary>
        /// Gets all task states.
        /// </summary>
        public IReadOnlyDictionary<string, TaskState> AllTaskStates
        {
            get
            {
                lock (_lock)
                {
                    return _states.ToDictionary(k => k.Key, v => v.Value);
                }
            }
        }

        /// <summary>
        /// Gets all task results that have completed.
        /// </summary>
        public IReadOnlyDictionary<string, TaskResult> AllTaskResults
        {
            get
            {
                lock (_lock)
                {
                    return _results.ToDictionary(k => k.Key, v => v.Value);
                }
            }
        }

        /// <summary>
        /// Starts a task with the specified priority.
        /// </summary>
        /// <param name="task">The task to start.</param>
        /// <param name="priority">The task priority.</param>
        /// <param name="cancellationToken">Optional shared cancellation token source.</param>
        /// <returns>The task identifier.</returns>
        public string StartTask(TaskBase task, TaskPriority priority, CancellationTokenSource? cancellationToken = null)
        {
            lock (_lock)
            {
                // Check if cancellation was requested
                if (_cts.Token.IsCancellationRequested)
                {
                    // Notify and return early
                    TaskStateChanged?.Invoke(this, new TaskStateChangedEventArgs(task.Id, TaskState.Cancelled));
                    return task.Id;
                }

                // Cancel any previously running task with same id if needed
                if (_tasks.TryGetValue(task.Id, out var existingTask))
                {
                    // Could stop existing task or throw
                    throw new InvalidOperationException($"Task {task.Id} already exists.");
                }

                // Set priority
                task.Priority = priority;

                // If a shared cancellation token was provided, link it
                if (cancellationToken != null)
                {
                    // We'll use the provided token's source
                    // The task should use this.Token for its cancellation
                }

                _tasks.TryAdd(task.Id, task);
                _states.TryAdd(task.Id, TaskState.Waiting);

                // Start the task
                _ = Task.Run(async () =>
                {
                    try
                    {
                        SetState(task.Id, TaskState.Running);
                        var result = await task.RunAsync(_cts.Token);
                        SetState(task.Id, TaskState.Completed);
                        _results.TryAdd(task.Id, result);
                        OnTaskCompleted(task.Id, result);
                    }
                    catch (OperationCanceledException)
                    {
                        SetState(task.Id, TaskState.Cancelled);
                        OnTaskStateChanged(task.Id, TaskState.Cancelled);
                    }
                    catch (Exception ex)
                    {
                        SetState(task.Id, TaskState.Failed);
                        var result = new TaskResult(TaskState.Failed, $"Task failed: {ex.Message}", ex);
                        _results.TryAdd(task.Id, result);
                        OnTaskCompleted(task.Id, result);
                    }
                }, _cts.Token);

                return task.Id;
            }
        }

        /// <summary>
        /// Stops all running tasks.
        /// </summary>
        public void StopAll()
        {
            lock (_lock)
            {
                _cts.Cancel();
                // Reset the cancellation token source so new tasks can be started
                _cts = new CancellationTokenSource();
                // All tasks in Running state will get OperationCanceledException
                foreach (var taskId in _states.Keys.ToList())
                {
                    _states[taskId] = TaskState.Cancelled;
                    _results.TryAdd(taskId, new TaskResult(TaskState.Cancelled, "All tasks stopped"));
                    OnTaskStateChanged(taskId, TaskState.Cancelled);
                    OnTaskCompleted(taskId, new TaskResult(TaskState.Cancelled, "All tasks stopped"));
                }
            }
        }

        /// <summary>
        /// Stops a specific task.
        /// </summary>
        /// <param name="taskId">The task identifier.</param>
        public void StopTask(string taskId)
        {
            lock (_lock)
            {
                if (_states.TryGetValue(taskId, out var state) && state == TaskState.Running)
                {
                    _cts.Cancel();
                    _states[taskId] = TaskState.Cancelled;
                    _results.TryAdd(taskId, new TaskResult(TaskState.Cancelled, $"Task {taskId} stopped"));
                    OnTaskStateChanged(taskId, TaskState.Cancelled);
                    OnTaskCompleted(taskId, new TaskResult(TaskState.Cancelled, $"Task {taskId} stopped"));
                }
            }
        }

        /// <summary>
        /// Gets the current state of a task by its identifier.
        /// </summary>
        /// <param name="taskId">The task identifier.</param>
        /// <returns>The current task state, or null if not found.</returns>
        public TaskState? GetTaskState(string taskId)
        {
            lock (_lock)
            {
                return _states.TryGetValue(taskId, out var state) ? state : null;
            }
        }

        /// <summary>
        /// Gets the result of a completed task.
        /// </summary>
        /// <param name="taskId">The task identifier.</param>
        /// <returns>The task result, or null if not yet completed.</returns>
        public TaskResult? GetTaskResult(string taskId)
        {
            lock (_lock)
            {
                return _results.TryGetValue(taskId, out var result) ? result : null;
            }
        }

        /// <summary>
        /// Raised when a task state changes.
        /// </summary>
        protected virtual void OnTaskStateChanged(string taskId, TaskState newState)
        {
            TaskStateChanged?.Invoke(this, new TaskStateChangedEventArgs(taskId, newState));
        }

        /// <summary>
        /// Raised when a task completes.
        /// </summary>
        protected virtual void OnTaskCompleted(string taskId, TaskResult result)
        {
            TaskCompleted?.Invoke(this, new TaskResultEventArgs(taskId, result));
        }
    }
}