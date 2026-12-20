namespace EEE.Components.UI;

public static class AutoplayScheduler
{
    private static readonly object Gate = new();
    private static readonly List<Registration> Registrations = [];
    private static Task? _loopTask;

    public static IDisposable Register(TimeSpan interval, Func<Task> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (interval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(interval));

        var registration = new Registration(interval, callback);
        lock (Gate)
        {
            Registrations.Add(registration);
            if (_loopTask is not { IsCompleted: false })
                _loopTask = Task.Run(RunAsync);
        }
        return registration;
    }

    private static async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        while (await timer.WaitForNextTickAsync().ConfigureAwait(false))
        {
            List<Registration> due = [];
            var now = DateTime.UtcNow;
            lock (Gate)
            {
                foreach (var registration in Registrations)
                {
                    if (registration.IsDisposed || registration.IsRunning || now < registration.NextTick)
                        continue;

                    registration.IsRunning = true;
                    registration.NextTick = now + registration.Interval;
                    due.Add(registration);
                }
            }

            foreach (var registration in due)
            {
                _ = RunRegistrationAsync(registration).ContinueWith(
                    task => System.Diagnostics.Trace.TraceError($"Carousel autoplay failed: {task.Exception}"),
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }
    }

    private static async Task RunRegistrationAsync(Registration registration)
    {
        try
        {
            await MainThread.InvokeOnMainThreadAsync(registration.Callback).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            System.Diagnostics.Trace.TraceWarning($"Carousel autoplay update was interrupted: {exception}");
        }
        finally
        {
            lock (Gate)
                registration.IsRunning = false;
        }
    }

    private sealed class Registration(TimeSpan interval, Func<Task> callback) : IDisposable
    {
        public TimeSpan Interval { get; } = interval;
        public Func<Task> Callback { get; } = callback;
        public DateTime NextTick { get; set; } = DateTime.UtcNow + interval;
        public bool IsRunning { get; set; }
        public bool IsDisposed { get; private set; }

        public void Dispose()
        {
            lock (Gate)
            {
                if (IsDisposed)
                    return;

                IsDisposed = true;
                Registrations.Remove(this);
            }
        }
    }
}
