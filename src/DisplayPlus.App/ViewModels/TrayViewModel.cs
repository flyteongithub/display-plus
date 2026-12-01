using System.Collections.ObjectModel;
using System.Windows.Input;
using DisplayPlus.App.Mvvm;
using DisplayPlus.App.Services;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.App.ViewModels;

internal sealed record TrayProfile(Profile Profile, bool IsActive)
{
    public string Name => Profile.Name;

    public string Glyph => Glyphs.For(Profile.Icon);

    public string HotkeyText => HotkeyService.Describe(Profile.Hotkey);
}

/// <summary>The little panel that opens from the tray icon: one click per profile.</summary>
internal sealed class TrayViewModel : ObservableObject
{
    private readonly AppHost _host;
    private string _status = "";

    public TrayViewModel(AppHost host, Action open, Action openSettings, Action quit, Action close)
    {
        _host = host;
        OpenCommand = new RelayCommand(() =>
        {
            close();
            open();
        });
        SettingsCommand = new RelayCommand(() =>
        {
            close();
            openSettings();
        });
        QuitCommand = new RelayCommand(quit);
        ApplyCommand = new RelayCommand<TrayProfile>(async item =>
        {
            close();
            await _host.ApplyProfileAsync(item.Profile, fromShortcut: true);
        });

        Refresh();
    }

    public ObservableCollection<TrayProfile> Profiles { get; } = [];

    public bool HasNoProfiles => Profiles.Count == 0;

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    public ICommand ApplyCommand { get; }

    public ICommand OpenCommand { get; }

    public ICommand SettingsCommand { get; }

    public ICommand QuitCommand { get; }

    public void Refresh()
    {
        Profiles.Clear();
        foreach (var profile in _host.Settings.Profiles)
        {
            Profiles.Add(new TrayProfile(profile, ProfileChecks.IsActive(profile, _host.Snapshot)));
        }

        var active = Profiles.FirstOrDefault(p => p.IsActive);
        var count = _host.Snapshot.Active.Count();
        Status = active is not null
            ? $"{active.Name} · {count} display{(count == 1 ? "" : "s")} on"
            : $"{count} display{(count == 1 ? "" : "s")} on";
        OnPropertyChanged(nameof(HasNoProfiles));
    }
}
