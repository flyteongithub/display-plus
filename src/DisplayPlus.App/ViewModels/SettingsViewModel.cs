using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Input;
using DisplayPlus.App.Mvvm;
using DisplayPlus.App.Services;
using DisplayPlus.Core.Hotkeys;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.App.ViewModels;

/// <summary>The settings page.</summary>
internal sealed class SettingsViewModel : ObservableObject, IDisposable
{
    public const string RepositoryUrl = "https://github.com/flyteongithub/display-plus";

    private readonly AppHost _host;
    private string? _cycleProblem;

    public SettingsViewModel(AppHost host)
    {
        _host = host;
        OpenFolderCommand = new RelayCommand(OpenFolder);
        OpenWebsiteCommand = new RelayCommand(() => Open(RepositoryUrl));
        ClearCycleCommand = new RelayCommand(() => CycleHotkey = null, () => CycleHotkey is not null);
        if (_host.Hotkeys is { } hotkeys)
        {
            hotkeys.Changed += UpdateCycleProblem;
        }

        _host.SettingsChanged += OnSettingsChanged;
        _host.ProfilesChanged += OnProfilesChanged;
        UpdateCycleProblem();
    }

    public bool StartWithWindows
    {
        get => _host.Settings.StartWithWindows;
        set
        {
            _host.SetStartWithWindows(value);
            OnPropertyChanged();
        }
    }

    /// <summary>"None", then every profile.</summary>
    public IReadOnlyList<StartupChoice> StartupChoices =>
        [StartupChoice.None, .. _host.Settings.Profiles.Select(p => new StartupChoice(p.Id, p.Name))];

    public StartupChoice SelectedStartup
    {
        get => _host.Settings.StartupProfileId is { } id && _host.Settings.FindProfile(id) is { } profile
            ? new StartupChoice(profile.Id, profile.Name)
            : StartupChoice.None;
        set
        {
            // The list hands back null while it's being refilled.
            if (value is null || value.Id == _host.Settings.StartupProfileId)
            {
                return;
            }

            _host.SetStartupProfile(value.Id);
            OnPropertyChanged();
        }
    }

    public bool ShowSwitchOverlay
    {
        get => _host.Settings.ShowSwitchOverlay;
        set
        {
            _host.ChangeSettings(s => s.ShowSwitchOverlay = value);
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<ThemeChoice> Themes => ThemeChoice.All;

    public ThemeChoice SelectedTheme
    {
        get => new(_host.Settings.Theme);
        set
        {
            if (value is null)
            {
                return;
            }

            _host.ChangeSettings(s => s.Theme = value.Theme);
            OnPropertyChanged();
        }
    }

    public Hotkey? CycleHotkey
    {
        get => _host.Settings.CycleHotkey;
        set
        {
            if (value == _host.Settings.CycleHotkey)
            {
                return;
            }

            if (value is { } hotkey)
            {
                if (hotkey.Problem is { } problem)
                {
                    CycleProblem = problem;
                    OnPropertyChanged();
                    return;
                }

                if (ProfileChecks.HotkeyClash(_host.Settings, hotkey, exceptProfile: null, exceptCycle: true) is { } owner)
                {
                    CycleProblem = $"{HotkeyService.Describe(hotkey)} is already used by {owner}.";
                    OnPropertyChanged();
                    return;
                }
            }

            CycleProblem = null;
            _host.ChangeSettings(s => s.CycleHotkey = value);
            OnPropertyChanged();
        }
    }

    public string? CycleProblem
    {
        get => _cycleProblem;
        private set => SetProperty(ref _cycleProblem, value);
    }

    public string SettingsFolder => Path.GetDirectoryName(_host.SettingsPath) ?? "";

    public string VersionText
    {
        get
        {
            var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
            var plus = version.IndexOf('+');
            return "Version " + (plus > 0 ? version[..plus] : version);
        }
    }

    public ICommand OpenFolderCommand { get; }

    public ICommand OpenWebsiteCommand { get; }

    public ICommand ClearCycleCommand { get; }

    private void OnSettingsChanged()
    {
        OnPropertyChanged(nameof(StartWithWindows));
        OnPropertyChanged(nameof(SelectedStartup));
    }

    // Names and the list of profiles can change from the tray or a deleted profile.
    private void OnProfilesChanged()
    {
        OnPropertyChanged(nameof(StartupChoices));
        OnPropertyChanged(nameof(SelectedStartup));
    }

    public void Dispose()
    {
        _host.SettingsChanged -= OnSettingsChanged;
        _host.ProfilesChanged -= OnProfilesChanged;
        if (_host.Hotkeys is { } hotkeys)
        {
            hotkeys.Changed -= UpdateCycleProblem;
        }
    }

    private void UpdateCycleProblem()
    {
        if (_host.Settings.CycleHotkey is not null && _host.Hotkeys?.CycleFailed == true)
        {
            CycleProblem = "Another app is already using this shortcut. Pick a different one.";
        }
    }

    private void OpenFolder()
    {
        Directory.CreateDirectory(SettingsFolder);
        Open(SettingsFolder);
    }

    private static void Open(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // No browser or Explorer to hand it to. Not worth an error box.
        }
    }
}
