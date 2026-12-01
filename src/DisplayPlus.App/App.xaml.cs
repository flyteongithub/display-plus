using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using DisplayPlus.App.Controls;
using DisplayPlus.App.Services;
using DisplayPlus.App.ViewModels;
using DisplayPlus.App.Views;
using DisplayPlus.Core.Demo;
using DisplayPlus.Core.Profiles;
using DisplayPlus.Windows;

namespace DisplayPlus.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private AppHost? _host;
    private ShellWindow? _shell;
    private TrayIcon? _tray;
    private HotkeyService? _hotkeys;
    private MainWindow? _main;
    private TrayFlyout? _flyout;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;
        var options = StartupOptions.Parse(e.Args);

        if (options.RenderTo is { } folder)
        {
            _ = UiSnapshot.RunAsync(this, folder);
            return;
        }

        if (options.Apply is { } name)
        {
            Shutdown(await ApplyAndExitAsync(name, options.Demo));
            return;
        }

        _instance = SingleInstance.TryClaim();
        if (_instance is null)
        {
            // Already running. That copy has been asked to show its window.
            Shutdown();
            return;
        }

        _host = CreateHost(options.Demo);
        try
        {
            await _host.StartAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Display+ couldn't start: {ex.Message}", "Display+", MessageBoxButton.OK, MessageBoxImage.Error);
            CleanUp();
            Shutdown(1);
            return;
        }

        _shell = new ShellWindow();
        _hotkeys = new HotkeyService(_shell.Handle);
        _host.Hotkeys = _hotkeys;
        _hotkeys.ProfileRequested += async id =>
        {
            if (_host.Settings.FindProfile(id) is { } profile)
            {
                await _host.ApplyProfileAsync(profile, fromShortcut: true);
            }
        };
        _hotkeys.CycleRequested += async () => await _host.ApplyNextAsync();
        _shell.HotkeyPressed += _hotkeys.OnPressed;
        _hotkeys.Register(_host.Settings);
        HotkeyBox.CaptureStarted += _hotkeys.Suspend;
        HotkeyBox.CaptureEnded += _hotkeys.Resume;

        _tray = new TrayIcon(_shell.Handle);
        _tray.Show();
        _shell.TrayClicked += OnTrayClicked;
        _shell.TaskbarRestarted += () => _tray.Show();
        _shell.DisplaysChanged += async () => await _host.RefreshAsync();

        _host.SnapshotChanged += UpdateTrayTip;
        _host.ProfilesChanged += UpdateTrayTip;
        _host.Switched += OnSwitched;
        UpdateTrayTip();

        _instance.Listen(() => Dispatcher.BeginInvoke(ShowMainWindow));

        if (!options.Tray || _host.IsFirstRun)
        {
            ShowMainWindow();
        }

        // --tray means Windows started us at sign-in. Switch to the startup profile, if one is picked.
        if (options.Tray && !_host.IsFirstRun)
        {
            await _host.SwitchAtStartupAsync();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        CleanUp();
        base.OnExit(e);
    }

    internal static AppHost CreateHost(bool demo, string? settingsPath = null)
    {
        if (demo)
        {
            var hardware = new DemoHardware();
            var path = settingsPath ?? Path.Combine(Path.GetTempPath(), "Display+ demo", "settings.json");
            return new AppHost(hardware, hardware, hardware, path, isDemo: true);
        }

        return new AppHost(new WindowsDisplaySystem(), new WindowsAudio(), new WindowsMonitorControl(), settingsPath ?? SettingsStore.DefaultPath, isDemo: false);
    }

    /// <summary>"--apply TV": switch and quit. Exit code 0 worked, 1 no such profile, 2 it failed.</summary>
    private static async Task<int> ApplyAndExitAsync(string name, bool demo)
    {
        var host = CreateHost(demo);
        await host.LoadAsync();
        if (host.Settings.FindProfile(name) is not { } profile)
        {
            return 1;
        }

        // Deliberately no save: a copy running in the tray may have newer settings in memory.
        var outcome = await host.ApplyProfileAsync(profile, fromShortcut: false);
        return outcome.Succeeded ? 0 : 2;
    }

    internal void ShowMainWindow()
    {
        if (_host is null)
        {
            return;
        }

        if (_main is null)
        {
            _main = new MainWindow(_host, KeepChangesWindow.AskAsync);
            _main.Closed += (_, _) => _main = null;
        }

        _main.Show();
        if (_main.WindowState == WindowState.Minimized)
        {
            _main.WindowState = WindowState.Normal;
        }

        _main.Activate();
    }

    private void ShowSettings()
    {
        ShowMainWindow();
        _main?.ViewModel.OpenSettings();
    }

    private void OnTrayClicked(bool left)
    {
        if (_host is null || _shell is null)
        {
            return;
        }

        if (left)
        {
            ToggleFlyout();
        }
        else
        {
            ShowTrayMenu();
        }
    }

    private void ToggleFlyout()
    {
        if (_host is null)
        {
            return;
        }

        if (_flyout is { IsVisible: true })
        {
            _flyout.HideFlyout();
            return;
        }

        // Clicking the icon while the panel is open hides it first (it loses focus). Don't reopen it.
        if (_flyout is not null && DateTime.UtcNow - _flyout.HiddenAt < TimeSpan.FromMilliseconds(350))
        {
            return;
        }

        _flyout ??= new TrayFlyout(new TrayViewModel(_host, ShowMainWindow, ShowSettings, Quit, () => _flyout?.HideFlyout()));
        _flyout.ViewModel.Refresh();
        WindowPlacement.Place(_flyout, WindowPlacement.WorkArea(Native.MonitorUnderCursor()), WindowPlacement.Anchor.NearTray, activate: true);
        Native.SetForegroundWindow(new WindowInteropHelper(_flyout).Handle);
    }

    private void ShowTrayMenu()
    {
        if (_host is null || _shell is null)
        {
            return;
        }

        var menu = new ContextMenu();
        foreach (var profile in _host.Settings.Profiles)
        {
            var item = new MenuItem
            {
                Header = profile.Name,
                InputGestureText = HotkeyService.Describe(profile.Hotkey),
                IsChecked = ProfileChecks.IsActive(profile, _host.Snapshot),
            };
            item.Click += async (_, _) => await _host.ApplyProfileAsync(profile, fromShortcut: true);
            menu.Items.Add(item);
        }

        if (menu.Items.Count > 0)
        {
            menu.Items.Add(new Separator());
        }

        menu.Items.Add(MenuItem("Open Display+", ShowMainWindow));
        menu.Items.Add(MenuItem("Settings", ShowSettings));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem("Quit", Quit));

        // The menu only closes on an outside click if our window is in the foreground.
        Native.SetForegroundWindow(_shell.Handle);
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.IsOpen = true;

        static MenuItem MenuItem(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => action();
            return item;
        }
    }

    private void OnSwitched(Profile profile, ApplyOutcome outcome)
    {
        if (_host is null)
        {
            return;
        }

        // Failures always show. Successes only if the setting is on.
        if (!outcome.Succeeded)
        {
            OverlayWindow.ShowSwitch(Glyphs.For(profile.Icon), $"Couldn't switch to {profile.Name}", outcome.Message, problem: true);
        }
        else if (_host.Settings.ShowSwitchOverlay)
        {
            var detail = outcome.Notes.Count > 0 ? string.Join(" ", outcome.Notes) : null;
            OverlayWindow.ShowSwitch(Glyphs.For(profile.Icon), profile.Name, detail, problem: outcome.Notes.Count > 0);
        }
    }

    private void UpdateTrayTip()
    {
        if (_host is null || _tray is null)
        {
            return;
        }

        var active = _host.ActiveProfile;
        _tray.SetTip(active is null ? "Display+" : $"Display+ · {active.Name}");
    }

    private void Quit()
    {
        _flyout?.Close();
        _main?.Close();
        CleanUp();
        Shutdown();
    }

    private void CleanUp()
    {
        _hotkeys?.UnregisterAll();
        _tray?.Dispose();
        _tray = null;
        _shell?.Dispose();
        _shell = null;
        _host?.SaveNow();
        _instance?.Dispose();
        _instance = null;
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(e.Exception.Message, "Display+", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
