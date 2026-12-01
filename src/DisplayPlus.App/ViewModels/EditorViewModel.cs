using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using DisplayPlus.App.Mvvm;
using DisplayPlus.App.Services;
using DisplayPlus.Core.Hotkeys;
using DisplayPlus.Core.Matching;
using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.App.ViewModels;

/// <summary>
/// The right-hand page: the arrangement canvas and the settings for one display. Edits either
/// the live setup (changes wait for Apply) or a profile (changes save straight away).
/// </summary>
internal sealed class EditorViewModel : ObservableObject, IDisposable
{
    private const double CanvasPadding = 28;
    private const double MaxScale = 0.2;
    private const double TileGap = 3;

    private readonly AppHost _host;
    private readonly Func<Task<bool>>? _confirmKeep;
    private readonly DispatcherTimer _saveTimer;
    private Profile? _profile;
    private DisplayTileViewModel? _selectedTile;
    private bool _isDirty;
    private string _status = "";
    private string _notes = "";
    private string? _hotkeyProblem;
    private AudioChoice? _selectedAudio;
    private IReadOnlyList<AudioChoice> _audioChoices = [];
    private bool _loading;

    // The current fit of desktop pixels onto the canvas.
    private double _viewWidth;
    private double _viewHeight;
    private double _scale = 0.1;
    private double _offsetX;
    private double _offsetY;
    private bool _dragging;

    public EditorViewModel(AppHost host, Profile? profile, Func<Task<bool>>? confirmKeep)
    {
        _host = host;
        _profile = profile;
        _confirmKeep = confirmKeep;
        MonitorControls = new MonitorControlsViewModel(host);

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _saveTimer.Tick += (_, _) => SaveProfile();

        ApplyCommand = new AsyncCommand(ApplyLiveAsync, () => IsDirty && !_host.IsApplying);
        RevertCommand = new RelayCommand(Reload, () => IsDirty);
        SaveAsProfileCommand = new RelayCommand(SaveAsProfile);
        ApplyProfileCommand = new AsyncCommand(ApplyProfileAsync, () => !_host.IsApplying);
        DeleteCommand = new RelayCommand(Delete);
        RecaptureCommand = new RelayCommand(Recapture);
        ClearHotkeyCommand = new RelayCommand(() => Hotkey = null, () => Hotkey is not null);
        SetIconCommand = new RelayCommand<IconChoice>(choice => Icon = choice.Icon);

        _host.SnapshotChanged += OnSnapshotChanged;
        _host.SettingsChanged += OnSettingsChanged;
        if (_host.Hotkeys is { } hotkeys)
        {
            hotkeys.Changed += UpdateHotkeyProblem;
        }

        Reload();
    }

    /// <summary>A new profile was made from this page and should be selected.</summary>
    public event Action<Guid>? ProfileCreated;

    /// <summary>This page's profile was deleted.</summary>
    public event Action? ProfileDeleted;

    public bool IsLive => _profile is null;

    public bool IsProfile => _profile is not null;

    public Guid? ProfileId => _profile?.Id;

    public ObservableCollection<DisplayTileViewModel> Tiles { get; } = [];

    public ObservableCollection<DisplayTileViewModel> CanvasTiles { get; } = [];

    public ObservableCollection<DisplayTileViewModel> OffTiles { get; } = [];

    /// <summary>Displays duplicating another one. They share that display's tile on the canvas.</summary>
    public ObservableCollection<DisplayTileViewModel> MirrorTiles { get; } = [];

    public bool HasOffTiles => OffTiles.Count > 0;

    public bool HasMirrorTiles => MirrorTiles.Count > 0;

    public bool HasStrip => HasOffTiles || HasMirrorTiles;

    public MonitorControlsViewModel MonitorControls { get; }

    public DisplayTileViewModel? SelectedTile
    {
        get => _selectedTile;
        set
        {
            if (_selectedTile == value)
            {
                return;
            }

            if (_selectedTile is not null)
            {
                _selectedTile.IsSelected = false;
            }

            _selectedTile = value;
            if (value is not null)
            {
                value.IsSelected = true;
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSelection));
            OnPropertyChanged(nameof(ShowMonitorControls));
            if (IsLive)
            {
                _ = MonitorControls.LoadAsync(value?.Present);
            }
        }
    }

    public bool HasSelection => SelectedTile is not null;

    public bool ShowMonitorControls => IsLive && SelectedTile is { IsConnected: true };

    public string Title => _profile?.Name ?? "Current setup";

    public string Subtitle => IsLive
        ? "Change anything here, then apply. You get 15 seconds to confirm, in case a display goes blank."
        : "Changes save as you go. Apply it here, from the tray or with its shortcut.";

    public bool IsDirty
    {
        get => _isDirty;
        private set
        {
            if (SetProperty(ref _isDirty, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    /// <summary>What applying this profile right now would skip or adjust.</summary>
    public string Notes
    {
        get => _notes;
        private set => SetProperty(ref _notes, value);
    }

    // Profile header.

    public string Name
    {
        get => _profile?.Name ?? "";
        set
        {
            if (_profile is null || value == _profile.Name)
            {
                return;
            }

            _profile = _profile with { Name = string.IsNullOrWhiteSpace(value) ? "Untitled" : value.Trim() };
            OnPropertyChanged();
            OnPropertyChanged(nameof(Title));
            ScheduleSave();
        }
    }

    public ProfileIcon Icon
    {
        get => _profile?.Icon ?? ProfileIcon.Monitor;
        set
        {
            if (_profile is null || value == _profile.Icon)
            {
                return;
            }

            _profile = _profile with { Icon = value };
            OnPropertyChanged();
            OnPropertyChanged(nameof(IconGlyph));
            ScheduleSave();
        }
    }

    public string IconGlyph => Glyphs.For(Icon);

    public IReadOnlyList<IconChoice> IconChoices => IconChoice.All;

    public Hotkey? Hotkey
    {
        get => _profile?.Hotkey;
        set
        {
            if (_profile is null || value == _profile.Hotkey)
            {
                return;
            }

            if (value is { } hotkey)
            {
                if (hotkey.Problem is { } problem)
                {
                    HotkeyProblem = problem;
                    OnPropertyChanged();
                    return;
                }

                if (ProfileChecks.HotkeyClash(_host.Settings, hotkey, _profile.Id) is { } owner)
                {
                    HotkeyProblem = $"{HotkeyService.Describe(hotkey)} is already used by {owner}.";
                    OnPropertyChanged();
                    return;
                }
            }

            HotkeyProblem = null;
            _profile = _profile with { Hotkey = value };
            OnPropertyChanged();
            SaveProfile();
        }
    }

    public string? HotkeyProblem
    {
        get => _hotkeyProblem;
        private set => SetProperty(ref _hotkeyProblem, value);
    }

    /// <summary>Switch to this profile by itself when all of its displays are plugged in.</summary>
    public bool AutoSwitch
    {
        get => _profile?.AutoSwitch ?? false;
        set
        {
            if (_profile is null || value == _profile.AutoSwitch)
            {
                return;
            }

            _profile = _profile with { AutoSwitch = value };
            OnPropertyChanged();
            SaveProfile();
        }
    }

    /// <summary>
    /// Switch to this profile when Display+ starts with Windows. Only one profile can be it, so
    /// turning it on here takes it off any other.
    /// </summary>
    public bool IsStartupProfile
    {
        get => _profile is not null && StartupSwitch.Pick(_host.Settings)?.Id == _profile.Id;
        set
        {
            if (_profile is null || value == IsStartupProfile)
            {
                return;
            }

            var wasStarting = _host.Settings.StartWithWindows;
            _host.SetStartupProfile(value ? _profile.Id : null);
            OnPropertyChanged();
            if (value && !wasStarting)
            {
                Status = "Turned on Start with Windows too, so this can happen.";
            }
        }
    }

    public IReadOnlyList<AudioChoice> AudioChoices
    {
        get => _audioChoices;
        private set => SetProperty(ref _audioChoices, value);
    }

    public AudioChoice? SelectedAudio
    {
        get => _selectedAudio;
        set
        {
            if (value is null || value == _selectedAudio)
            {
                return;
            }

            _selectedAudio = value;
            OnPropertyChanged();
            if (_profile is not null && !_loading && _profile.Audio != value.Target)
            {
                _profile = _profile with { Audio = value.Target };
                ScheduleSave();
            }
        }
    }

    public ICommand ApplyCommand { get; }

    public ICommand RevertCommand { get; }

    public ICommand SaveAsProfileCommand { get; }

    public ICommand ApplyProfileCommand { get; }

    public ICommand DeleteCommand { get; }

    public ICommand RecaptureCommand { get; }

    public ICommand ClearHotkeyCommand { get; }

    public ICommand SetIconCommand { get; }

    /// <summary>Builds the profile the page currently shows.</summary>
    public Profile ToProfile()
    {
        var displays = Tiles.Where(t => IsLive || t.InProfile).Select(t => t.ToProfileDisplay()).ToList();
        return (_profile ?? new Profile { Name = "Current setup" }) with { Displays = displays };
    }

    // Arrangement canvas.

    public void Fit(double width, double height)
    {
        _viewWidth = width;
        _viewHeight = height;
        if (_dragging || width <= 0 || height <= 0)
        {
            return;
        }

        var rects = CanvasTiles.Select(t => t.DesktopRect).ToList();
        if (rects.Count == 0)
        {
            return;
        }

        var minX = rects.Min(r => r.X);
        var minY = rects.Min(r => r.Y);
        var boxWidth = Math.Max(1, rects.Max(r => r.Right) - minX);
        var boxHeight = Math.Max(1, rects.Max(r => r.Bottom) - minY);

        _scale = Math.Min(MaxScale, Math.Min((width - 2 * CanvasPadding) / boxWidth, (height - 2 * CanvasPadding) / boxHeight));
        _scale = Math.Max(_scale, 0.005);
        _offsetX = (width - boxWidth * _scale) / 2 - minX * _scale;
        _offsetY = (height - boxHeight * _scale) / 2 - minY * _scale;

        foreach (var tile in CanvasTiles)
        {
            Place(tile);
        }
    }

    public void BeginDrag(DisplayTileViewModel tile)
    {
        SelectedTile = tile;
        _dragging = true;
    }

    /// <summary>Moves a tile to a canvas position, snapping it to the edges of the others.</summary>
    public void DragTo(DisplayTileViewModel tile, double left, double top)
    {
        var rect = tile.DesktopRect;
        var x = (int)Math.Round((left + TileGap - _offsetX) / _scale);
        var y = (int)Math.Round((top + TileGap - _offsetY) / _scale);
        var others = CanvasTiles.Where(t => t != tile).Select(t => t.DesktopRect).ToList();
        var snapped = LayoutMath.Snap(rect.MoveTo(x, y), others, (int)Math.Max(8, 14 / _scale));
        tile.MoveTo(snapped.X, snapped.Y, userEdit: false);
        Place(tile);
    }

    public void EndDrag(DisplayTileViewModel tile, bool moved)
    {
        _dragging = false;
        if (moved)
        {
            var others = CanvasTiles.Where(t => t != tile).Select(t => t.DesktopRect).ToList();
            var rect = tile.DesktopRect;
            if (others.Count > 0 && (!others.Any(rect.Touches) || others.Any(rect.Overlaps)))
            {
                rect = LayoutMath.Attach(rect, others);
            }

            tile.MoveTo(rect.X, rect.Y, userEdit: false);
            TidyLayout();
            OnEdited(tile, EventArgs.Empty);
        }

        Fit(_viewWidth, _viewHeight);
    }

    private void Place(DisplayTileViewModel tile)
    {
        var rect = tile.DesktopRect;
        tile.Left = _offsetX + rect.X * _scale + TileGap;
        tile.Top = _offsetY + rect.Y * _scale + TileGap;
        tile.CanvasWidth = Math.Max(24, rect.Width * _scale - 2 * TileGap);
        tile.CanvasHeight = Math.Max(16, rect.Height * _scale - 2 * TileGap);
        tile.IsCompact = tile.CanvasWidth < 140 || tile.CanvasHeight < 96;
    }

    // Loading and keeping in step with the hardware.

    private void Reload()
    {
        _loading = true;
        try
        {
            var selectedKey = SelectedTile?.Key;
            foreach (var tile in Tiles)
            {
                Detach(tile);
            }

            Tiles.Clear();
            var snapshot = _host.Snapshot;

            if (_profile is null)
            {
                foreach (var display in snapshot.Displays)
                {
                    Tiles.Add(MakeTile(display.Key, display.Name, display.Connector, null, display, inProfile: true));
                }
            }
            else
            {
                var match = DisplayMatcher.Match(
                    _profile.Displays.Select(d => d.Display).ToList(),
                    snapshot.Displays.Select(d => d.Key).ToList());

                var used = new HashSet<int>();
                for (var i = 0; i < _profile.Displays.Count; i++)
                {
                    var entry = _profile.Displays[i];
                    var present = match[i] >= 0 ? snapshot.Displays[match[i]] : null;
                    if (match[i] >= 0)
                    {
                        used.Add(match[i]);
                    }

                    var remembered = MemoryFor(entry.Display.DevicePath)?.Name;
                    var name = present?.Name ?? (string.IsNullOrEmpty(remembered) ? entry.Name : remembered);
                    Tiles.Add(MakeTile(entry.Display, name, present?.Connector ?? ConnectorKind.Other, entry, present, inProfile: true));
                }

                // Displays connected now that the profile doesn't know. They're left alone unless turned on here.
                for (var i = 0; i < snapshot.Displays.Count; i++)
                {
                    if (!used.Contains(i))
                    {
                        var display = snapshot.Displays[i];
                        var tile = MakeTile(display.Key, display.Name, display.Connector, new ProfileDisplay { Display = display.Key, Enabled = false }, display, inProfile: false);
                        Tiles.Add(tile);
                    }
                }

                LoadHeader();
            }

            Regroup();
            TidyLayout();
            SelectedTile = Tiles.FirstOrDefault(t => t.Key == selectedKey)
                ?? CanvasTiles.FirstOrDefault(t => t.Primary)
                ?? Tiles.FirstOrDefault();

            IsDirty = false;
            UpdateNotes();
        }
        finally
        {
            _loading = false;
        }

        Fit(_viewWidth, _viewHeight);
    }

    private void OnSnapshotChanged()
    {
        if (_dragging)
        {
            return;
        }

        if (IsProfile)
        {
            FlushSave();
            Reload();
            return;
        }

        if (!IsDirty)
        {
            Reload();
            return;
        }

        // Keep unapplied edits, just refresh what the displays offer.
        foreach (var tile in Tiles)
        {
            var present = _host.Snapshot.Find(tile.Key.DevicePath);
            tile.Refresh(present, MemoryFor(tile.Key.DevicePath));
        }

        OnPropertyChanged(nameof(ShowMonitorControls));
    }

    private DisplayTileViewModel MakeTile(DisplayKey key, string name, ConnectorKind connector, ProfileDisplay? entry, DisplayInfo? present, bool inProfile)
    {
        var tile = new DisplayTileViewModel(key, name, connector, allowLeave: IsProfile || present is not { IsActive: true }) { InProfile = inProfile };
        var liveMirror = IsLive && present is not null ? _host.Snapshot.MirrorSourceOf(present)?.Key : null;
        tile.Load(entry, present, MemoryFor(present?.Key.DevicePath ?? key.DevicePath), liveMirror);
        tile.Edited += OnEdited;
        tile.EnabledChanged += OnEnabledChanged;
        tile.BecamePrimary += OnBecamePrimary;
        tile.MirrorChanged += OnMirrorChanged;
        return tile;
    }

    private void Detach(DisplayTileViewModel tile)
    {
        tile.Edited -= OnEdited;
        tile.EnabledChanged -= OnEnabledChanged;
        tile.BecamePrimary -= OnBecamePrimary;
        tile.MirrorChanged -= OnMirrorChanged;
    }

    private DisplayMemory? MemoryFor(string devicePath) =>
        _host.Settings.Displays.TryGetValue(devicePath, out var memory) ? memory : null;

    private void LoadHeader()
    {
        if (_profile is null)
        {
            return;
        }

        var choices = new List<AudioChoice> { new(null, true) };
        choices.AddRange(_host.AudioOutputs.Select(d => new AudioChoice(new AudioTarget(d.Id, d.Name), true)));
        if (_profile.Audio is { } saved && saved.FindIn(_host.AudioOutputs) is null)
        {
            choices.Add(new AudioChoice(saved, false));
        }

        AudioChoices = choices;
        _selectedAudio = _profile.Audio is { } audio
            ? choices.FirstOrDefault(c => c.Target is { } t && (t.Id == audio.Id || t.Name == audio.Name)) ?? choices[0]
            : choices[0];

        OnPropertyChanged(nameof(SelectedAudio));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(IconGlyph));
        OnPropertyChanged(nameof(Hotkey));
        OnPropertyChanged(nameof(AutoSwitch));
        UpdateHotkeyProblem();
    }

    // Reacting to edits.

    private void OnEdited(object? sender, EventArgs e)
    {
        if (_loading)
        {
            return;
        }

        if (sender is DisplayTileViewModel { Enabled: true, IsMirror: false })
        {
            TidyLayout();
            Fit(_viewWidth, _viewHeight);
        }

        if (IsLive)
        {
            IsDirty = true;
            Status = "";
        }
        else
        {
            ScheduleSave();
        }
    }

    private void OnEnabledChanged(object? sender, EventArgs e)
    {
        if (sender is not DisplayTileViewModel tile)
        {
            return;
        }

        tile.InProfile = true;
        var others = CanvasTiles.Where(t => t != tile).ToList();
        if (tile.Enabled)
        {
            // Turning a display on gives it its own space; it can be made a duplicate after.
            tile.SetMirror(null);
            var rect = tile.DesktopRect;
            var spot = LayoutMath.RightOf(others.Select(t => t.DesktopRect), rect.Width, rect.Height);
            tile.MoveTo(spot.X, spot.Y, userEdit: false);
            if (!others.Any(t => t.Primary))
            {
                tile.ForcePrimary();
            }
        }
        else if (tile.Primary)
        {
            tile.ClearPrimary();
            others.FirstOrDefault()?.ForcePrimary();
        }

        Regroup();
        Fit(_viewWidth, _viewHeight);
    }

    private void OnMirrorChanged(object? sender, EventArgs e)
    {
        if (sender is not DisplayTileViewModel tile)
        {
            return;
        }

        tile.InProfile = true;
        if (tile.IsMirror)
        {
            // A duplicate can't be the main display; hand the role to the display it copies.
            if (tile.Primary)
            {
                tile.ClearPrimary();
                Tiles.FirstOrDefault(t => t.Key == tile.MirrorOf)?.ForcePrimary();
            }
        }
        else
        {
            var rect = tile.DesktopRect;
            var spot = LayoutMath.RightOf(CanvasTiles.Where(t => t != tile).Select(t => t.DesktopRect), rect.Width, rect.Height);
            tile.MoveTo(spot.X, spot.Y, userEdit: false);
        }

        Regroup();
        TidyLayout();
        Fit(_viewWidth, _viewHeight);
    }

    private void OnBecamePrimary(object? sender, EventArgs e)
    {
        foreach (var tile in Tiles.Where(t => t != sender && t.Primary))
        {
            tile.ClearPrimary();
        }
    }

    /// <summary>
    /// Splits tiles into the canvas (own space), duplicates and displays that are off, numbers
    /// them and works out what each one can duplicate.
    /// </summary>
    private void Regroup()
    {
        // A duplicate needs the display it copies to be on with its own space. If that's gone,
        // it gets its own space back, next to the others.
        foreach (var tile in Tiles.Where(t => t.Enabled && t.IsMirror).ToList())
        {
            var main = Tiles.FirstOrDefault(t => t.Key == tile.MirrorOf);
            if (main is null || !main.Enabled || main.IsMirror || main == tile)
            {
                tile.SetMirror(null);
                var rect = tile.DesktopRect;
                var spot = LayoutMath.RightOf(Tiles.Where(t => t != tile && t.Enabled && !t.IsMirror).Select(t => t.DesktopRect), rect.Width, rect.Height);
                tile.MoveTo(spot.X, spot.Y, userEdit: false);
            }
        }

        var on = Tiles.Where(t => t.Enabled && !t.IsMirror).OrderBy(t => t.X).ThenBy(t => t.Y).ToList();
        var mirrors = Tiles.Where(t => t.Enabled && t.IsMirror).ToList();
        var off = Tiles.Where(t => !t.Enabled).ToList();

        Sync(CanvasTiles, on);
        Sync(MirrorTiles, mirrors);
        Sync(OffTiles, off);
        OnPropertyChanged(nameof(HasOffTiles));
        OnPropertyChanged(nameof(HasMirrorTiles));
        OnPropertyChanged(nameof(HasStrip));

        var number = 1;
        foreach (var tile in on.Concat(mirrors).Concat(off))
        {
            tile.NumberText = "";
            tile.Number = number++;
        }

        foreach (var tile in Tiles)
        {
            var copies = mirrors.Where(m => m.MirrorOf == tile.Key).ToList();
            tile.NumberText = string.Join(" | ", new[] { tile.Number }.Concat(copies.Select(c => c.Number)));
            tile.AlsoOnText = copies.Count > 0 ? "Also on " + string.Join(", ", copies.Select(c => c.Name)) : "";
            tile.MirrorText = tile.IsMirror && Tiles.FirstOrDefault(t => t.Key == tile.MirrorOf) is { } main
                ? $"Same as {main.Number}"
                : tile.StatusText;

            // Only displays with their own space can be copied, and a display others copy can't
            // become a copy itself.
            var choices = new List<MirrorChoice> { MirrorChoice.Extend };
            if (copies.Count == 0)
            {
                choices.AddRange(on.Where(t => t != tile).Select(t => new MirrorChoice(t.Key, t.Name)));
            }

            tile.MirrorChoices = choices;
            tile.CanDisable = !(tile.Enabled && !tile.IsMirror && on.Count == 1);
        }

        if (on.Count > 0 && !on.Any(t => t.Primary))
        {
            on[0].ForcePrimary();
        }
    }

    private static void Sync(ObservableCollection<DisplayTileViewModel> target, List<DisplayTileViewModel> wanted)
    {
        for (var i = target.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(target[i]))
            {
                target.RemoveAt(i);
            }
        }

        foreach (var tile in wanted.Where(t => !target.Contains(t)))
        {
            target.Add(tile);
        }
    }

    /// <summary>Keeps the canvas a layout Windows would accept: no overlaps, nothing floating.</summary>
    private void TidyLayout()
    {
        var on = CanvasTiles.ToList();
        if (on.Count == 0)
        {
            return;
        }

        var rects = on.Select(t => t.DesktopRect).ToList();
        var primary = Math.Max(0, on.FindIndex(t => t.Primary));
        var fixedUp = LayoutMath.Repair(rects, primary);
        for (var i = 0; i < on.Count; i++)
        {
            on[i].MoveTo(fixedUp[i].X, fixedUp[i].Y, userEdit: false);
        }
    }

    private void UpdateNotes()
    {
        if (_profile is null)
        {
            Notes = "";
            return;
        }

        var plan = ProfilePlanner.Plan(ToProfile(), _host.Snapshot);
        Notes = string.Join(" ", plan.Issues.Where(i => i.Severity != IssueSeverity.Info).Select(i => i.Message));
    }

    private void UpdateHotkeyProblem()
    {
        if (_profile is null)
        {
            return;
        }

        if (_profile.Hotkey is not null && _host.Hotkeys?.Failed(_profile.Id) == true)
        {
            HotkeyProblem = "Another app is already using this shortcut. Pick a different one.";
        }
        else if (HotkeyProblem?.StartsWith("Another app", StringComparison.Ordinal) == true)
        {
            HotkeyProblem = null;
        }
    }

    // Saving and applying.

    private void ScheduleSave()
    {
        if (_loading || _profile is null)
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void FlushSave()
    {
        if (_saveTimer.IsEnabled)
        {
            SaveProfile();
        }
    }

    private void SaveProfile()
    {
        _saveTimer.Stop();
        if (_profile is null)
        {
            return;
        }

        _profile = ToProfile();
        _host.UpsertProfile(_profile);
        UpdateNotes();
    }

    private async Task ApplyLiveAsync()
    {
        var before = _host.Snapshot;
        var plan = ProfilePlanner.Plan(ToProfile(), before);
        if (!plan.CanApply)
        {
            Status = plan.FirstProblem ?? "That can't be applied.";
            return;
        }

        Status = "Applying...";
        var outcome = await _host.ApplyAsync(plan, audio: null);
        if (!outcome.Succeeded)
        {
            Status = outcome.Message;
            return;
        }

        if (outcome.Changed && _confirmKeep is not null && !await _confirmKeep())
        {
            var undo = ProfilePlanner.Plan(ProfileFactory.Capture(before, "Before"), _host.Snapshot);
            await _host.ApplyAsync(undo, audio: null);
            Status = "Put back the way it was.";
        }
        else
        {
            Status = outcome.Notes.Count > 0 ? string.Join(" ", outcome.Notes) : "";
        }

        IsDirty = false;
        Reload();
    }

    private async Task ApplyProfileAsync()
    {
        if (_profile is null)
        {
            return;
        }

        FlushSave();
        Status = "Switching...";
        var outcome = await _host.ApplyProfileAsync(_profile, fromShortcut: false);
        Status = outcome.Succeeded
            ? string.Join(" ", new[] { outcome.Message }.Concat(outcome.Notes))
            : outcome.Message;
    }

    private void SaveAsProfile()
    {
        var on = Tiles.Where(t => t.Enabled).ToList();
        var icon = on.Count > 1 ? ProfileIcon.Both
            : on.Count == 1 && on[0].Present is { } present ? ProfileFactory.IconFor(present)
            : ProfileIcon.Monitor;

        var suggested = on.Count > 1 ? "Everything on"
            : icon == ProfileIcon.Tv ? "TV"
            : on.Count == 1 ? on[0].Name
            : "New profile";

        var profile = ToProfile() with
        {
            Id = Guid.NewGuid(),
            Name = ProfileChecks.UniqueName(_host.Settings.Profiles, suggested),
            Icon = icon,
            Hotkey = null,
            Audio = null,
        };

        _host.UpsertProfile(profile);
        ProfileCreated?.Invoke(profile.Id);
    }

    private void Recapture()
    {
        if (_profile is null)
        {
            return;
        }

        var captured = ProfileFactory.Capture(_host.Snapshot, _profile.Name);
        _profile = _profile with { Displays = captured.Displays };
        _host.UpsertProfile(_profile);
        Reload();
        Status = "Updated to match how the displays are set up now.";
    }

    private void Delete()
    {
        if (_profile is null)
        {
            return;
        }

        var answer = MessageBox.Show(
            $"Delete the profile \"{_profile.Name}\"?",
            "Display+",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Question,
            MessageBoxResult.Cancel);

        if (answer != MessageBoxResult.OK)
        {
            return;
        }

        _saveTimer.Stop();
        var id = _profile.Id;
        _profile = null;
        _host.RemoveProfile(id);
        ProfileDeleted?.Invoke();
    }

    private void OnSettingsChanged() => OnPropertyChanged(nameof(IsStartupProfile));

    public void Dispose()
    {
        FlushSave();
        _host.SnapshotChanged -= OnSnapshotChanged;
        _host.SettingsChanged -= OnSettingsChanged;
        if (_host.Hotkeys is { } hotkeys)
        {
            hotkeys.Changed -= UpdateHotkeyProblem;
        }

        foreach (var tile in Tiles)
        {
            Detach(tile);
        }
    }
}
