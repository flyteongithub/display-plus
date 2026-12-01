namespace DisplayPlus.App.Services;

/// <summary>
/// Only one copy runs at a time. Starting it again just brings the running copy's window up.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\DisplayPlus-7d1c4a52";
    private const string ShowEventName = @"Local\DisplayPlus-7d1c4a52-show";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private readonly CancellationTokenSource _stop = new();

    private SingleInstance(Mutex mutex, EventWaitHandle showEvent)
    {
        _mutex = mutex;
        _showEvent = showEvent;
    }

    /// <summary>Null when another copy is already running (and has been asked to show itself).</summary>
    public static SingleInstance? TryClaim()
    {
        var mutex = new Mutex(true, MutexName, out var first);
        var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        if (!first)
        {
            showEvent.Set();
            showEvent.Dispose();
            mutex.Dispose();
            return null;
        }

        return new SingleInstance(mutex, showEvent);
    }

    /// <summary>Calls <paramref name="onShow"/> (on a background thread) each time a second copy starts.</summary>
    public void Listen(Action onShow)
    {
        var thread = new Thread(() =>
        {
            var handles = new[] { _showEvent, _stop.Token.WaitHandle };
            while (WaitHandle.WaitAny(handles) == 0)
            {
                onShow();
            }
        })
        {
            IsBackground = true,
            Name = "Display+ single instance",
        };

        thread.Start();
    }

    public void Dispose()
    {
        // The listener thread wakes on the cancel and stops. The event handle goes with the process.
        _stop.Cancel();
        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Released on another thread already. Nothing to do.
        }

        _mutex.Dispose();
    }
}

/// <summary>Command line switches.</summary>
internal sealed record StartupOptions
{
    /// <summary>Start hidden in the tray. Used when starting with Windows.</summary>
    public bool Tray { get; init; }

    /// <summary>Pretend hardware, so the app can be tried anywhere.</summary>
    public bool Demo { get; init; }

    /// <summary>Apply a profile by name and quit, for scripts, Stream Deck buttons and shortcuts.</summary>
    public string? Apply { get; init; }

    /// <summary>CI: render screenshots of the UI with pretend hardware into this folder, then quit.</summary>
    public string? RenderTo { get; init; }

    public static StartupOptions Parse(IReadOnlyList<string> args)
    {
        var options = new StartupOptions();
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i].ToLowerInvariant();
            var next = i + 1 < args.Count ? args[i + 1] : null;
            switch (arg)
            {
                case "--tray" or "/tray" or "--minimized":
                    options = options with { Tray = true };
                    break;
                case "--demo":
                    options = options with { Demo = true };
                    break;
                case "--apply" or "--profile" when next is not null:
                    options = options with { Apply = next };
                    i++;
                    break;
                case "--render-to" when next is not null:
                    options = options with { RenderTo = next, Demo = true };
                    i++;
                    break;
            }
        }

        return options;
    }
}
