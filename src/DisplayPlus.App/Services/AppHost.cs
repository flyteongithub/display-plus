using System.IO;
using System.Windows;
using System.Windows.Threading;
using DisplayPlus.Core;
using DisplayPlus.Core.Demo;
using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;
using DisplayPlus.Core.Profiles;
using DisplayPlus.Windows;

namespace DisplayPlus.App.Services;

/// <summary>What happened when the app tried to switch displays, in words for people.</summary>
internal sealed record ApplyOutcome(bool Succeeded, bool Changed, string Message, IReadOnlyList<string> Notes);

/// <summary>
/// The app's state in one place: settings, the latest display snapshot, and the one way to
/// apply a profile, used by the window, the tray, hotkeys and the command line alike.
/// </summary>
internal sealed class AppHost
{
    private readonly DispatcherTimer _saveTimer;
    private readonly SemaphoreSlim _applyGate = new(1, 1);

    // Which displays were plugged in at the last refresh, for automatic switching.
    private string? _connected;

    // Some displays drop off and come back while they're being switched. Ignore plug events for a
    // few seconds after a switch so that can't set off another one.
    private DateTime _quietUntil;

    // Set while waiting to switch to the startup profile. Anything else switching first cancels it.
    private CancellationTokenSource? _startup;

    public AppHost(IDisplaySystem displays, IAudioSystem audio, IMonitorControl monitors, string settingsPath, bool isDemo)
    {
        Displays = displays;
        Audio = audio;
        Monitors = monitors;
        SettingsPath = settingsPath;
        IsDemo = isDemo;

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _saveTimer.Tick += (_, _) => SaveNow();
    }

    public IDisplaySystem Displays { get; }

    public IAudioSystem Audio { get; }

    public IMonitorControl Monitors { get; }

    public string SettingsPath { get; }

    public bool IsDemo { get; }

    public AppSettings Settings { get; private set; } = new();

    public bool IsFirstRun { get; private set; }

    public DisplaySnapshot Snapshot { get; private set; } = DisplaySnapshot.Empty;

    public IReadOnlyList<AudioDevice> AudioOutputs { get; private set; } = [];

    public HotkeyService? Hotkeys { get; set; }

    public bool IsApplying { get; private set; }

    public event Action? SnapshotChanged;

    public event Action? ProfilesChanged;

    public event Action? SettingsChanged;

    /// <summary>A profile was switched to from a shortcut, the tray or the command line.</summary>
    public event Action<Profile, ApplyOutcome>? Switched;

    public Profile? ActiveProfile => Settings.Profiles.FirstOrDefault(p => ProfileChecks.IsActive(p, Snapshot));

    /// <summary>Loads settings and reads the displays, with no first-run setup. For the command line.</summary>
    public async Task LoadAsync()
    {
        Settings = SettingsStore.Load(SettingsPath, out var isNew);
        IsFirstRun = isNew;
        if (Displays is DemoHardware demo)
        {
            demo.Teach(Settings.Displays);
        }

        await RefreshAsync();
    }

    public async Task StartAsync()
    {
        await LoadAsync();
        var isNew = IsFirstRun;

        if (isNew)
        {
            Settings.Profiles = ProfileFactory.Starters(Snapshot);
            SaveNow();
        }

        ApplyTheme();
        SyncAutostart();
    }

    public async Task RefreshAsync()
    {
        DisplaySnapshot raw;
        try
        {
            raw = await Displays.GetSnapshotAsync();
        }
        catch (DisplayException)
        {
            // Mid-change Windows sometimes refuses to answer. The next display message tries again.
            return;
        }

        Snapshot = DisplayMemories.Apply(raw, Settings.Displays, out var learned);
        if (learned)
        {
            SaveSoon();
        }

        AudioOutputs = await Task.Run(() =>
        {
            try
            {
                return Audio.GetOutputs();
            }
            catch (Exception)
            {
                return [];
            }
        });

        var connected = AutoSwitch.Connected(Snapshot);
        var plugged = _connected is not null && connected != _connected;
        _connected = connected;

        SnapshotChanged?.Invoke();

        if (plugged && !IsApplying && _startup is null && DateTime.UtcNow >= _quietUntil)
        {
            await SwitchAutomaticallyAsync();
        }
    }

    /// <summary>Displays were plugged in or unplugged. Switch to the best automatic profile, if any.</summary>
    private async Task SwitchAutomaticallyAsync()
    {
        var profile = AutoSwitch.Pick(Settings.Profiles, Snapshot);
        if (profile is null || ProfileChecks.IsActive(profile, Snapshot))
        {
            return;
        }

        await ApplyProfileAsync(profile, fromShortcut: true);
    }

    /// <summary>
    /// Started with Windows: switch to the startup profile, if one is picked. Waits a while for
    /// its displays to turn up and gives up quietly if anything else switches displays first. Only
    /// says something if it changed the displays or couldn't.
    /// </summary>
    public async Task SwitchAtStartupAsync()
    {
        if (StartupSwitch.Pick(Settings) is null)
        {
            return;
        }

        using var startup = new CancellationTokenSource();
        _startup = startup;
        var deadline = DateTime.UtcNow + StartupSwitch.Patience;
        try
        {
            while (true)
            {
                // Look it up each time: it could be edited, deleted or unpicked while waiting.
                if (StartupSwitch.Pick(Settings) is not { } profile)
                {
                    return;
                }

                await RefreshAsync();
                var lastTry = DateTime.UtcNow >= deadline;
                if (!startup.IsCancellationRequested && (lastTry || StartupSwitch.IsReady(profile, Snapshot)))
                {
                    var outcome = await ApplyProfileAsync(profile, fromShortcut: false, atStartup: true);
                    if (startup.IsCancellationRequested)
                    {
                        return;
                    }

                    if (outcome.Succeeded || lastTry)
                    {
                        if (outcome.Changed || !outcome.Succeeded)
                        {
                            Switched?.Invoke(profile, outcome);
                        }

                        return;
                    }
                }

                await Task.Delay(StartupSwitch.RetryEvery, startup.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // Something else switched the displays first. That wins.
        }
        finally
        {
            _startup = null;
        }
    }

    /// <summary>Plans and applies a profile, then switches sound if the profile says to.</summary>
    public async Task<ApplyOutcome> ApplyProfileAsync(Profile profile, bool fromShortcut, bool atStartup = false)
    {
        await RefreshAsync();
        var plan = ProfilePlanner.Plan(profile, Snapshot);
        var outcome = await ApplyAsync(plan, profile.Audio, atStartup);
        if (outcome.Succeeded)
        {
            Settings.LastProfileId = profile.Id;
            SaveSoon();
        }

        if (fromShortcut)
        {
            Switched?.Invoke(profile, outcome);
        }

        return outcome;
    }

    public async Task<ApplyOutcome> ApplyAsync(ApplyPlan plan, AudioTarget? audio, bool atStartup = false)
    {
        if (!plan.CanApply)
        {
            return new ApplyOutcome(false, false, plan.FirstProblem ?? "That can't be applied.", []);
        }

        if (!await _applyGate.WaitAsync(0))
        {
            return new ApplyOutcome(false, false, "Already switching displays.", []);
        }

        IsApplying = true;
        if (!atStartup)
        {
            // Someone switched before the startup profile got its turn. Don't undo their choice.
            _startup?.Cancel();
        }

        try
        {
            var result = plan.IsAlreadyApplied ? ApplyResult.NothingToDo : await Displays.ApplyAsync(plan);
            if (!result.Succeeded)
            {
                return new ApplyOutcome(false, false, result.Problems.FirstOrDefault() ?? "Windows wouldn't change the displays.", result.Problems);
            }

            var notes = plan.Issues.Where(i => i.Severity != IssueSeverity.Info).Select(i => i.Message).Concat(result.Problems).ToList();
            var changed = result.Changed;
            if (audio is not null)
            {
                var (found, switched) = await SwitchAudioAsync(audio);
                changed |= switched;
                if (!found)
                {
                    notes.Add($"Couldn't find the sound output \"{audio.Name}\".");
                }
            }

            await RefreshAsync();
            var message = changed ? $"Switched to {plan.Title}." : $"{plan.Title} is already set.";
            return new ApplyOutcome(true, changed, message, notes);
        }
        catch (Exception ex) when (ex is DisplayException or InvalidOperationException)
        {
            return new ApplyOutcome(false, false, ex.Message, []);
        }
        finally
        {
            IsApplying = false;
            _quietUntil = DateTime.UtcNow.AddSeconds(8);
            _applyGate.Release();
        }
    }

    public async Task<ApplyOutcome?> ApplyNextAsync()
    {
        var current = ActiveProfile?.Id ?? Settings.LastProfileId;
        var next = ProfileChecks.Next(Settings.Profiles, current);
        return next is null ? null : await ApplyProfileAsync(next, fromShortcut: true);
    }

    /// <summary>
    /// A TV's HDMI sound only appears once the TV is part of the desktop, and that can take a few
    /// seconds after the switch. So keep looking for a while before giving up.
    /// </summary>
    private async Task<(bool Found, bool Switched)> SwitchAudioAsync(AudioTarget target)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var outputs = await Task.Run(() =>
            {
                try
                {
                    return Audio.GetOutputs();
                }
                catch (Exception)
                {
                    return [];
                }
            });

            if (target.FindIn(outputs) is { } device)
            {
                if (device.IsDefault)
                {
                    return (true, false);
                }

                return (true, await Task.Run(() => Audio.SetDefault(device.Id)));
            }

            await Task.Delay(400);
        }

        return (false, false);
    }

    public void UpsertProfile(Profile profile)
    {
        var index = Settings.Profiles.FindIndex(p => p.Id == profile.Id);
        if (index >= 0)
        {
            Settings.Profiles[index] = profile;
        }
        else
        {
            Settings.Profiles.Add(profile);
        }

        ProfilesUpdated();
    }

    public void RemoveProfile(Guid id)
    {
        Settings.Profiles.RemoveAll(p => p.Id == id);
        if (Settings.StartupProfileId == id)
        {
            Settings.StartupProfileId = null;
            SettingsChanged?.Invoke();
        }

        ProfilesUpdated();
    }

    public void MoveProfile(Guid id, int offset)
    {
        var index = Settings.Profiles.FindIndex(p => p.Id == id);
        var target = index + offset;
        if (index < 0 || target < 0 || target >= Settings.Profiles.Count)
        {
            return;
        }

        (Settings.Profiles[index], Settings.Profiles[target]) = (Settings.Profiles[target], Settings.Profiles[index]);
        ProfilesUpdated();
    }

    public void ChangeSettings(Action<AppSettings> change)
    {
        change(Settings);
        SaveSoon();
        Hotkeys?.Register(Settings);
        ApplyTheme();
        SettingsChanged?.Invoke();
    }

    public void SetStartWithWindows(bool enabled)
    {
        ChangeSettings(s => s.StartWithWindows = enabled);
        SyncAutostart();
    }

    /// <summary>
    /// Picks the profile to switch to when Windows starts, or none. Picking one turns on starting
    /// with Windows too, since it does nothing otherwise.
    /// </summary>
    public void SetStartupProfile(Guid? id)
    {
        if (id is not null && !Settings.StartWithWindows)
        {
            ChangeSettings(s =>
            {
                s.StartupProfileId = id;
                s.StartWithWindows = true;
            });
            SyncAutostart();
            return;
        }

        ChangeSettings(s => s.StartupProfileId = id);
    }

    public void SaveSoon()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void SaveNow()
    {
        _saveTimer.Stop();
        try
        {
            SettingsStore.Save(Settings, SettingsPath);
        }
        catch (IOException)
        {
            // Another copy or a sync tool has the file open. The next change saves again.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private void ProfilesUpdated()
    {
        SaveSoon();
        Hotkeys?.Register(Settings);
        ProfilesChanged?.Invoke();
    }

    private void ApplyTheme()
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        var mode = Settings.Theme switch
        {
            AppTheme.Light => ThemeMode.Light,
            AppTheme.Dark => ThemeMode.Dark,
            _ => ThemeMode.System,
        };

        if (app.ThemeMode != mode)
        {
            app.ThemeMode = mode;
        }
    }

    private void SyncAutostart()
    {
        if (IsDemo || Environment.ProcessPath is not { } exe)
        {
            return;
        }

        try
        {
            // Rewrites the path too, in case the .exe was moved since last time.
            Autostart.Set(Settings.StartWithWindows, exe);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            // Locked-down PCs can block the Run key. The app still works without it.
        }
    }
}
