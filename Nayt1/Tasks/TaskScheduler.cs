namespace Nayt1.Tasks
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    public class TaskScheduler
    {
        private readonly ConcurrentDictionary<string, IAutomationTask> tasks = new();
        private readonly CancellationTokenSource globalCts = new();
        private readonly Timer timer;
        private readonly Action<string> logger;

        public event Action<string> TaskLogged;

        public TaskScheduler(Action<string> logger)
        {
            this.logger = logger ?? (_ => { });
            timer = new Timer(Tick, null, TimeSpan.Zero, TimeSpan.FromMilliseconds(200));
        }

        private void Tick(object state)
        {
            try
            {
                foreach (var task in tasks.Values)
                {
                    TaskLogged?.Invoke($"Gorev Durum: {task.Description} - {task.State}");
                }

                if (globalCts.Token.IsCancellationRequested)
                {
                    foreach (var task in tasks.Values)
                    {
                        task.Pause();
                    }
                }
            }
            catch { }
        }

        public void Register(IAutomationTask task)
        {
            if (tasks.TryAdd(task.Description, task))
            {
                logger($"Gorev kaydedildi: {task.Description}");
            }
            else
            {
                logger($"UyarilA: Ayni isimde Gorev zaten var: {task.Description}");
            }
        }

        public void Unregister(string description)
        {
            tasks.TryRemove(description, out _);
            logger($"Gorev kaldirildi: {description}");
        }

        public void Start(string description)
        {
            if (tasks.TryGetValue(description, out var task))
            {
                task.Start();
            }
            else
            {
                logger($"Bilgilendirme: Baslatilacak Gorev bulunamadi: {description}");
            }
        }

        public void Stop(string description)
        {
            if (tasks.TryGetValue(description, out var task))
            {
                task.Stop();
            }
        }

        public void Pause(string description)
        {
            if (tasks.TryGetValue(description, out var task))
            {
                task.Pause();
            }
        }

        public void StopAll()
        {
            globalCts.Cancel();
            foreach (var task in tasks.Values)
            {
                task.Stop();
            }
            globalCts = new CancellationTokenSource();
        }
    }
}