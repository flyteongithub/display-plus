using System.Collections.ObjectModel;
using System.Reflection;
using System.Windows.Input;
using DisplayPlus.App.Mvvm;
using DisplayPlus.App.Services;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.App.ViewModels;

/// <summary>An entry in the sidebar: the live setup or a profile.</summary>
internal sealed class SidebarItem : ObservableObject
{
    private Profile? _profile;
    private bool _isActive;
    private bool _hotkeyFailed;
    private bool _isStartup;

    public SidebarItem(Profile? profile) => _profile = profile;

    public Profile? Profile
    {
        get => _profile;
        set
        {
            _profile = value;
            OnPropertyChanged(string.Empty);
        }
    }

    public bool IsLive => _profile is null;

    public Guid? ProfileId => _profile?.Id;

    public string Title => _profile?.Name ?? "Current setup";

    public string Glyph => _profile is { } p ? Glyphs.For(p.Icon) : Glyphs.Home;

    public string HotkeyText => HotkeyService.Describe(_profile?.Hotkey);

    public bool HasHotkey => _profile?.Hotkey is not null;

    /// <summary>Switches by itself when its displays are plugged in.</summary>
    public bool IsAuto => _profile?.AutoSwitch == true;

    /// <summary>The displays look like this profile right now.</summary>
    public bool IsActive
    {
        get => _isActive;
        set => SetProperty(ref _isActive, value);
    }

    public bool HotkeyFailed
    {
        get => _hotkeyFailed;
        set => SetProperty(ref _hotkeyFailed, value);
    }

    /// <summary>Switched to when Windows starts.</summary>
    public bool IsStartup
    {
        get => _isStartup;
        set => SetProperty(ref _isStartup, value);
    }
}

internal sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly AppHost _host;
    private readonly Func<Task<bool>>? _confirmKeep;
    private SidebarItem? _selectedItem;
    private object? _page;
    private string _banner = "";

    public MainViewModel(AppHost host, Func<Task<bool>>? confirmKeep)
    {
        _host = host;
        _confirmKeep = confirmKeep;

        Live = new SidebarItem(null);
        NewProfileCommand = new RelayCommand(NewProfile);
        OpenSettingsCommand = new RelayCommand(OpenSettings);
        RefreshCommand = new AsyncCommand(_host.RefreshAsync);
        DismissBannerCommand = new RelayCommand(() => Banner = "");
        MoveUpCommand = new RelayCommand<SidebarItem>(item => Move(item, -1), item => item.ProfileId is not null);
        MoveDownCommand = new RelayCommand<SidebarItem>(item => Move(item, 1), item => item.ProfileId is not null);

        _host.ProfilesChanged += SyncProfiles;
        _host.SnapshotChanged += UpdateActive;
        _host.SettingsChanged += UpdateActive;
        if (_host.Hotkeys is { } hotkeys)
        {
            hotkeys.Changed += UpdateActive;
        }

        SyncProfiles();
        SelectedItem = Live;

        if (host.IsFirstRun && host.Settings.Profiles.Count > 0)
        {
            var keys = string.Join(", ", host.Settings.Profiles.Where(p => p.Hotkey is not null).Select(p => $"{HotkeyService.Describe(p.Hotkey)} for {p.Name}"));
            Banner = $"Display+ made {host.Settings.Profiles.Count} profiles from your displays. Try {keys}. It keeps running in the tray, so the shortcuts work with this window closed.";
        }
        else if (host.IsFirstRun)
        {
            Banner = "Set your displays up the way you like, then use Save as profile. Give each profile a shortcut to switch with one key press.";
        }
    }

    public SidebarItem Live { get; }

    public ObservableCollection<SidebarItem> Profiles { get; } = [];

    public bool HasNoProfiles => Profiles.Count == 0;

    public SidebarItem? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (_selectedItem == value)
            {
                return;
            }

            _selectedItem = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsLiveSelected));
            OnPropertyChanged(nameof(SelectedLive));
            OnPropertyChanged(nameof(SelectedProfile));
            if (value is not null)
            {
                ShowEditor(value.Profile);
            }
        }
    }

    /// <summary>Two-way with the "Current setup" button, which sits outside the profile list.</summary>
    public bool IsLiveSelected
    {
        get => SelectedItem == Live;
        set
        {
            if (value)
            {
                SelectedItem = Live;
            }
        }
    }

    /// <summary>The live entry when it's selected, for its one-item list next to the profiles.</summary>
    public SidebarItem? SelectedLive
    {
        get => _selectedItem == Live ? Live : null;
        set
        {
            if (value is not null)
            {
                SelectedItem = Live;
            }
        }
    }

    public IReadOnlyList<SidebarItem> LiveItems => [Live];

    public SidebarItem? SelectedProfile
    {
        get => _selectedItem is { IsLive: false } item ? item : null;
        set
        {
            if (value is not null)
            {
                SelectedItem = value;
            }
        }
    }

    public object? Page
    {
        get => _page;
        private set
        {
            var old = _page;
            if (SetProperty(ref _page, value))
            {
                (old as IDisposable)?.Dispose();
                OnPropertyChanged(nameof(IsSettingsOpen));
            }
        }
    }

    public EditorViewModel? Editor => Page as EditorViewModel;

    public bool IsSettingsOpen => Page is SettingsViewModel;

    public string Banner
    {
        get => _banner;
        set => SetProperty(ref _banner, value);
    }

    public string VersionText
    {
        get
        {
            var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
            var plus = version.IndexOf('+');
            return "v" + (plus > 0 ? version[..plus] : version);
        }
    }

    public string DemoText => _host.IsDemo ? "Demo mode: pretend displays" : "";

    public ICommand NewProfileCommand { get; }

    public ICommand OpenSettingsCommand { get; }

    public ICommand RefreshCommand { get; }

    public ICommand DismissBannerCommand { get; }

    public ICommand MoveUpCommand { get; }

    public ICommand MoveDownCommand { get; }

    public void SelectProfile(Guid id)
    {
        var item = Profiles.FirstOrDefault(p => p.ProfileId == id);
        if (item is not null)
        {
            SelectedItem = item;
            OnPropertyChanged(nameof(SelectedProfile));
        }
    }

    public void OpenSettings()
    {
        _selectedItem = null;
        OnPropertyChanged(nameof(SelectedItem));
        OnPropertyChanged(nameof(SelectedProfile));
        OnPropertyChanged(nameof(SelectedLive));
        OnPropertyChanged(nameof(IsLiveSelected));
        Page = new SettingsViewModel(_host);
    }

    private void ShowEditor(Profile? profile)
    {
        var editor = new EditorViewModel(_host, profile, _confirmKeep);
        editor.ProfileCreated += SelectProfile;
        editor.ProfileDeleted += () => SelectedItem = Live;
        Page = editor;
        OnPropertyChanged(nameof(Editor));
        OnPropertyChanged(nameof(SelectedProfile));
    }

    private void NewProfile()
    {
        var profile = ProfileFactory.Capture(_host.Snapshot, ProfileChecks.UniqueName(_host.Settings.Profiles, "New profile"));
        _host.UpsertProfile(profile);
        SelectProfile(profile.Id);
    }

    private void Move(SidebarItem item, int offset)
    {
        if (item.ProfileId is { } id)
        {
            _host.MoveProfile(id, offset);
        }
    }

    private void SyncProfiles()
    {
        var profiles = _host.Settings.Profiles;

        // Update in place so the selection and scroll position survive.
        for (var i = Profiles.Count - 1; i >= 0; i--)
        {
            if (profiles.All(p => p.Id != Profiles[i].ProfileId))
            {
                Profiles.RemoveAt(i);
            }
        }

        for (var i = 0; i < profiles.Count; i++)
        {
            var existing = Profiles.FirstOrDefault(p => p.ProfileId == profiles[i].Id);
            if (existing is null)
            {
                Profiles.Insert(Math.Min(i, Profiles.Count), new SidebarItem(profiles[i]));
                continue;
            }

            if (!ReferenceEquals(existing.Profile, profiles[i]))
            {
                existing.Profile = profiles[i];
            }

            var at = Profiles.IndexOf(existing);
            if (at != i)
            {
                Profiles.Move(at, i);
            }
        }

        OnPropertyChanged(nameof(HasNoProfiles));
        UpdateActive();
    }

    private void UpdateActive()
    {
        var startup = StartupSwitch.Pick(_host.Settings)?.Id;
        foreach (var item in Profiles)
        {
            item.IsStartup = item.ProfileId is { } profileId && profileId == startup;
            item.IsActive = item.Profile is { } profile && ProfileChecks.IsActive(profile, _host.Snapshot);
            item.HotkeyFailed = item.ProfileId is { } id && _host.Hotkeys?.Failed(id) == true;
        }
    }

    public void Dispose()
    {
        _host.ProfilesChanged -= SyncProfiles;
        _host.SnapshotChanged -= UpdateActive;
        _host.SettingsChanged -= UpdateActive;
        if (_host.Hotkeys is { } hotkeys)
        {
            hotkeys.Changed -= UpdateActive;
        }

        (Page as IDisposable)?.Dispose();
    }
}
