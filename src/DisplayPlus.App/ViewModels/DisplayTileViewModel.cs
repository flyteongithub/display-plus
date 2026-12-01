using DisplayPlus.App.Mvvm;
using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.App.ViewModels;

/// <summary>
/// One display in the editor: its settings, the choices it offers and where its tile sits on
/// the arrangement canvas. Used for the live setup and for profiles alike.
/// </summary>
public sealed class DisplayTileViewModel : ObservableObject
{
    private static readonly DisplayMode FallbackMode = new(1920, 1080, 60);

    private bool _enabled;
    private bool _primary;
    private int _width;
    private int _height;
    private int _refreshHz;
    private Rotation _rotation;
    private int _x;
    private int _y;
    private int? _scalePercent;
    private bool _hdr;
    private bool _isSelected;
    private bool _canDisable = true;
    private bool _isCompact;
    private double _left;
    private double _top;
    private double _canvasWidth;
    private double _canvasHeight;
    private int _number;
    private IReadOnlyList<DisplayMode> _modes = [];
    private IReadOnlyList<ResolutionChoice> _resolutions = [];
    private IReadOnlyList<RefreshChoice> _refreshRates = [];
    private IReadOnlyList<ScaleChoice> _scales = [];
    private bool _hdrSupported;
    private DisplayInfo? _present;
    private bool _loading;
    private bool _inProfile = true;
    private bool _hdrKnown;
    private DisplayKey? _mirrorOf;
    private IReadOnlyList<MirrorChoice> _mirrorChoices = [];
    private string _numberText = "";
    private string _alsoOnText = "";
    private string _mirrorText = "";

    public DisplayTileViewModel(DisplayKey key, string name, ConnectorKind connector, bool allowLeave)
    {
        Key = key;
        Name = name;
        Connector = connector;
        AllowLeave = allowLeave;
    }

    public DisplayKey Key { get; }

    public string Name { get; }

    public ConnectorKind Connector { get; }

    public string ConnectorText => Connector.DisplayName();

    /// <summary>
    /// Scaling and HDR can be left as Windows has them. True for profiles, and for displays that
    /// are off in the live setup, where the real values aren't known until they're on.
    /// </summary>
    public bool AllowLeave { get; }

    public string Glyph => Present is { } present ? Glyphs.For(present) : Glyphs.Monitor;

    /// <summary>Raised when someone changes a setting, not when the editor loads values in.</summary>
    public event EventHandler? Edited;

    /// <summary>Raised when the tile turns on or off, so the editor can move it on or off the canvas.</summary>
    public event EventHandler? EnabledChanged;

    /// <summary>Raised when this tile becomes the main display, so the editor can clear the others.</summary>
    public event EventHandler? BecamePrimary;

    /// <summary>Raised when the tile starts or stops duplicating another display.</summary>
    public event EventHandler? MirrorChanged;

    /// <summary>The display as Windows sees it right now. Null when it isn't connected.</summary>
    public DisplayInfo? Present
    {
        get => _present;
        set
        {
            if (SetProperty(ref _present, value))
            {
                OnPropertyChanged(nameof(IsConnected));
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(Glyph));
            }
        }
    }

    public bool IsConnected => Present is not null;

    /// <summary>
    /// False for a display that's connected but that the profile doesn't mention. Applying the
    /// profile leaves it alone, until it's switched on here.
    /// </summary>
    public bool InProfile
    {
        get => _inProfile;
        set
        {
            if (SetProperty(ref _inProfile, value))
            {
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public int Number
    {
        get => _number;
        set
        {
            SetProperty(ref _number, value);
            if (string.IsNullOrEmpty(NumberText))
            {
                NumberText = value.ToString();
            }
        }
    }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (value == _enabled || (!value && !CanDisable && !_loading))
            {
                OnPropertyChanged();
                return;
            }

            _enabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(CanEditMode));
            OnPropertyChanged(nameof(CanToggle));
            OnPropertyChanged(nameof(CanMakePrimary));
            if (!_loading)
            {
                EnabledChanged?.Invoke(this, EventArgs.Empty);
                Edited?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>False for the last display that's on. Turning everything off isn't allowed.</summary>
    public bool CanDisable
    {
        get => _canDisable;
        set
        {
            if (SetProperty(ref _canDisable, value))
            {
                OnPropertyChanged(nameof(CanToggle));
            }
        }
    }

    /// <summary>The on/off switch works, unless this is the last display that's on.</summary>
    public bool CanToggle => !Enabled || CanDisable;

    /// <summary>The main display switch only works on displays that are on and aren't main already.</summary>
    public bool CanMakePrimary => Enabled && !Primary && !IsMirror;

    /// <summary>Resolution and friends belong to the display being copied when this one is a duplicate.</summary>
    public bool CanEditMode => Enabled && !IsMirror;

    /// <summary>The display this one shows the same picture as, or null for its own space.</summary>
    public DisplayKey? MirrorOf => _mirrorOf;

    public bool IsMirror => _mirrorOf is not null;

    /// <summary>Set by the editor: its own space, or any other display that has its own space.</summary>
    public IReadOnlyList<MirrorChoice> MirrorChoices
    {
        get => _mirrorChoices;
        set
        {
            SetProperty(ref _mirrorChoices, value);
            OnPropertyChanged(nameof(SelectedMirror));
            OnPropertyChanged(nameof(HasMirrorChoices));
        }
    }

    public bool HasMirrorChoices => MirrorChoices.Count > 1;

    public MirrorChoice? SelectedMirror
    {
        get => MirrorChoices.FirstOrDefault(c => c.Key == _mirrorOf) ?? MirrorChoices.FirstOrDefault();
        set
        {
            if (value is null || value.Key == _mirrorOf)
            {
                return;
            }

            SetMirror(value.Key);
            if (!_loading)
            {
                MirrorChanged?.Invoke(this, EventArgs.Empty);
                Edited?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>What the tile shows as its number: "1", or "1 | 2" when others duplicate it.</summary>
    public string NumberText
    {
        get => _numberText;
        set => SetProperty(ref _numberText, value);
    }

    /// <summary>"Also on LG TV" under the name of a display others duplicate.</summary>
    public string AlsoOnText
    {
        get => _alsoOnText;
        set => SetProperty(ref _alsoOnText, value);
    }

    /// <summary>"Same as AOC Q27G4SDR" for a duplicate.</summary>
    public string MirrorText
    {
        get => _mirrorText;
        set => SetProperty(ref _mirrorText, value);
    }

    /// <summary>Used by the editor when the display a duplicate copies goes away.</summary>
    public void SetMirror(DisplayKey? key)
    {
        _mirrorOf = key;
        OnPropertyChanged(nameof(MirrorOf));
        OnPropertyChanged(nameof(IsMirror));
        OnPropertyChanged(nameof(SelectedMirror));
        OnPropertyChanged(nameof(CanEditMode));
        OnPropertyChanged(nameof(CanMakePrimary));
        OnPropertyChanged(nameof(StatusText));
    }

    public bool Primary
    {
        get => _primary;
        set
        {
            if (value == _primary)
            {
                return;
            }

            // The main display can only be handed over, never just switched off.
            if (!value && !_loading)
            {
                OnPropertyChanged();
                return;
            }

            _primary = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(CanMakePrimary));
            if (!_loading && value)
            {
                BecamePrimary?.Invoke(this, EventArgs.Empty);
                Edited?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public int Width => _width;

    public int Height => _height;

    public int RefreshHz => _refreshHz;

    public Rotation Rotation => _rotation;

    public int X => _x;

    public int Y => _y;

    public int? ScalePercent => _scalePercent;

    public bool Hdr
    {
        get => _hdr;
        set
        {
            var changed = value != _hdr || !_hdrKnown;
            _hdr = value;
            _hdrKnown = true;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedHdr));
            OnPropertyChanged(nameof(HdrStateText));
            if (changed && !_loading)
            {
                Edited?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public bool HdrSupported
    {
        get => _hdrSupported;
        private set
        {
            if (SetProperty(ref _hdrSupported, value))
            {
                OnPropertyChanged(nameof(ShowHdrToggle));
                OnPropertyChanged(nameof(ShowHdrChoice));
            }
        }
    }

    public string HdrStateText => _hdr ? "On" : "Off";

    /// <summary>A plain on/off switch while the real HDR state is known.</summary>
    public bool ShowHdrToggle => HdrSupported && !AllowLeave;

    /// <summary>On, off or don't change, for profiles and displays that are off.</summary>
    public bool ShowHdrChoice => HdrSupported && AllowLeave;

    public IReadOnlyList<HdrChoice> HdrChoices => HdrChoice.All;

    public HdrChoice SelectedHdr
    {
        get => new(_hdrKnown ? _hdr : null);
        set
        {
            if (value is null || value.On == (_hdrKnown ? _hdr : null))
            {
                return;
            }

            _hdrKnown = value.On is not null;
            _hdr = value.On ?? false;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Hdr));
            if (!_loading)
            {
                Edited?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public IReadOnlyList<ResolutionChoice> Resolutions
    {
        get => _resolutions;
        private set => SetProperty(ref _resolutions, value);
    }

    public IReadOnlyList<RefreshChoice> RefreshRates
    {
        get => _refreshRates;
        private set => SetProperty(ref _refreshRates, value);
    }

    public IReadOnlyList<RotationChoice> Rotations => RotationChoice.All;

    public IReadOnlyList<ScaleChoice> Scales
    {
        get => _scales;
        private set
        {
            SetProperty(ref _scales, value);
            OnPropertyChanged(nameof(HasScales));
        }
    }

    public bool HasScales => Scales.Count > 0;

    public ResolutionChoice? SelectedResolution
    {
        get => Resolutions.FirstOrDefault(r => r.Width == _width && r.Height == _height);
        set
        {
            if (value is null || (value.Width == _width && value.Height == _height))
            {
                return;
            }

            _width = value.Width;
            _height = value.Height;
            UpdateRefreshRates();

            // Keep the refresh rate if the new resolution has it, otherwise take the fastest.
            if (RefreshRates.All(r => r.Hz != _refreshHz) && RefreshRates.Count > 0)
            {
                _refreshHz = RefreshRates[0].Hz;
            }

            ModeChanged();
        }
    }

    public RefreshChoice? SelectedRefresh
    {
        get => RefreshRates.FirstOrDefault(r => r.Hz == _refreshHz);
        set
        {
            if (value is null || value.Hz == _refreshHz)
            {
                return;
            }

            _refreshHz = value.Hz;
            ModeChanged();
        }
    }

    public RotationChoice SelectedRotation
    {
        get => new(_rotation);
        set
        {
            if (value is null || value.Rotation == _rotation)
            {
                return;
            }

            _rotation = value.Rotation;
            ModeChanged();
        }
    }

    public ScaleChoice? SelectedScale
    {
        get => Scales.FirstOrDefault(s => s.Percent == _scalePercent);
        set
        {
            if (value is null || value.Percent == _scalePercent)
            {
                return;
            }

            _scalePercent = value.Percent;
            OnPropertyChanged();
            Edited?.Invoke(this, EventArgs.Empty);
        }
    }

    public string Summary => _width > 0 ? $"{_width} × {_height} · {_refreshHz} Hz" : "";

    public string StatusText =>
        !IsConnected ? "Not connected"
        : !InProfile ? "Not in this profile"
        : !Enabled ? "Off"
        : IsMirror ? "Duplicate"
        : Primary ? "Main display"
        : "On";

    /// <summary>Where it sits on the desktop, in pixels, after rotation.</summary>
    public PixelRect DesktopRect
    {
        get
        {
            var mode = _width > 0 ? new DisplayMode(_width, _height, _refreshHz) : Present?.PreferredMode ?? FallbackMode;
            var (w, h) = mode.SizeFor(_rotation);
            return new PixelRect(_x, _y, w, h);
        }
    }

    // Canvas placement, set by the editor when it fits the layout into the view.

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public bool IsCompact
    {
        get => _isCompact;
        set => SetProperty(ref _isCompact, value);
    }

    public double Left
    {
        get => _left;
        set => SetProperty(ref _left, value);
    }

    public double Top
    {
        get => _top;
        set => SetProperty(ref _top, value);
    }

    public double CanvasWidth
    {
        get => _canvasWidth;
        set => SetProperty(ref _canvasWidth, value);
    }

    public double CanvasHeight
    {
        get => _canvasHeight;
        set => SetProperty(ref _canvasHeight, value);
    }

    /// <summary>Moves the tile on the desktop. Used by dragging and when a display turns on.</summary>
    public void MoveTo(int x, int y, bool userEdit)
    {
        if (x == _x && y == _y)
        {
            return;
        }

        _x = x;
        _y = y;
        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
        if (userEdit)
        {
            Edited?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Hands the main display role to another tile.</summary>
    public void ClearPrimary()
    {
        _primary = false;
        OnPropertyChanged(nameof(Primary));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CanMakePrimary));
    }

    public void ForcePrimary()
    {
        _primary = true;
        OnPropertyChanged(nameof(Primary));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CanMakePrimary));
    }

    /// <summary>Fills the tile from a profile entry, falling back to what the display is doing now.</summary>
    public void Load(ProfileDisplay? entry, DisplayInfo? present, DisplayMemory? memory, DisplayKey? liveMirrorOf = null)
    {
        _loading = true;
        try
        {
            Present = present;
            SetOptions(present, memory);

            var mode = entry?.Mode ?? present?.CurrentMode ?? (present is not null ? ModePicker.Best(present) : null)
                ?? memory?.Modes.FirstOrDefault();

            _width = mode?.Width ?? 0;
            _height = mode?.Height ?? 0;
            _refreshHz = mode?.RefreshHz ?? 0;
            _rotation = entry?.Rotation ?? present?.Rotation ?? Rotation.None;
            var position = entry?.Position ?? (present is { IsActive: true } ? present.Position : PixelPoint.Origin);
            _x = position.X;
            _y = position.Y;
            // For a display that's off, Windows' remembered scaling and HDR aren't readable, so
            // leave them alone rather than guess.
            var known = present is { IsActive: true };
            _scalePercent = entry is not null ? entry.ScalePercent : known ? present!.Scale?.CurrentPercent : null;
            _hdrKnown = entry is not null ? entry.Hdr is not null : known && present!.Hdr is not null;
            _hdr = entry?.Hdr ?? (known ? present!.Hdr?.Enabled : null) ?? false;

            Enabled = entry?.Enabled ?? present?.IsActive ?? false;
            _mirrorOf = Enabled ? entry?.MirrorOf ?? liveMirrorOf : null;
            _primary = Enabled && (entry?.Primary ?? present?.IsPrimary ?? false);

            UpdateRefreshRates();
            EnsureCurrentChoicesListed();
            RaiseAll();
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>Updates what the display offers, keeping the chosen settings.</summary>
    public void Refresh(DisplayInfo? present, DisplayMemory? memory)
    {
        _loading = true;
        try
        {
            Present = present;
            SetOptions(present, memory);
            UpdateRefreshRates();
            EnsureCurrentChoicesListed();
            RaiseAll();
        }
        finally
        {
            _loading = false;
        }
    }

    public ProfileDisplay ToProfileDisplay() => new()
    {
        Display = Key,
        Enabled = Enabled,
        Primary = Enabled && Primary,
        Mode = _width > 0 ? new DisplayMode(_width, _height, _refreshHz) : null,
        Rotation = _rotation,
        Position = new PixelPoint(_x, _y),
        ScalePercent = _scalePercent,
        Hdr = HdrSupported && _hdrKnown ? _hdr : null,
        MirrorOf = Enabled ? _mirrorOf : null,
    };

    private void SetOptions(DisplayInfo? present, DisplayMemory? memory)
    {
        _modes = present?.Modes is { Count: > 0 } live ? live : memory?.Modes ?? [];
        var native = present?.PreferredMode;
        Resolutions = ModePicker.Resolutions(_modes)
            .Select(m => new ResolutionChoice(m.Width, m.Height, native is { } n && m.SameResolution(n)))
            .ToList();

        var scale = present?.Scale ?? (memory is { ScaleOptions.Count: > 0 }
            ? new ScaleInfo(memory.RecommendedScale, memory.RecommendedScale, memory.ScaleOptions)
            : null);

        var scales = new List<ScaleChoice>();
        if (AllowLeave)
        {
            scales.Add(new ScaleChoice(null, false));
        }

        var steps = scale?.Available ?? (AllowLeave ? ScalingMath.Steps.Take(8).ToList() : []);
        scales.AddRange(steps.Select(p => new ScaleChoice(p, p == scale?.RecommendedPercent)));
        Scales = scales;

        HdrSupported = present?.Hdr?.Supported ?? memory?.HdrSupported ?? false;
    }

    private void UpdateRefreshRates()
    {
        var rates = ModePicker.RefreshRates(_modes, _width, _height).Select(hz => new RefreshChoice(hz)).ToList();
        if (_refreshHz > 0 && rates.All(r => r.Hz != _refreshHz))
        {
            rates.Add(new RefreshChoice(_refreshHz));
            rates = rates.OrderByDescending(r => r.Hz).ToList();
        }

        RefreshRates = rates;
    }

    // A profile can hold a mode or scale the display doesn't list (yet). Show it rather than a blank box.
    private void EnsureCurrentChoicesListed()
    {
        if (_width > 0 && Resolutions.All(r => r.Width != _width || r.Height != _height))
        {
            Resolutions = Resolutions.Append(new ResolutionChoice(_width, _height, false))
                .OrderByDescending(r => (long)r.Width * r.Height).ToList();
        }

        if (Scales.All(s => s.Percent != _scalePercent))
        {
            if (_scalePercent is null && !AllowLeave)
            {
                _scalePercent = Scales.FirstOrDefault()?.Percent;
            }
            else
            {
                Scales = Scales.Append(new ScaleChoice(_scalePercent, false)).OrderBy(s => s.Percent ?? 0).ToList();
            }
        }
    }

    private void ModeChanged()
    {
        OnPropertyChanged(nameof(SelectedResolution));
        OnPropertyChanged(nameof(SelectedRefresh));
        OnPropertyChanged(nameof(SelectedRotation));
        OnPropertyChanged(nameof(Width));
        OnPropertyChanged(nameof(Height));
        OnPropertyChanged(nameof(RefreshHz));
        OnPropertyChanged(nameof(Rotation));
        OnPropertyChanged(nameof(Summary));
        if (!_loading)
        {
            Edited?.Invoke(this, EventArgs.Empty);
        }
    }

    private void RaiseAll()
    {
        OnPropertyChanged(nameof(Enabled));
        OnPropertyChanged(nameof(Primary));
        OnPropertyChanged(nameof(Hdr));
        OnPropertyChanged(nameof(SelectedHdr));
        OnPropertyChanged(nameof(HdrStateText));
        OnPropertyChanged(nameof(SelectedScale));
        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CanEditMode));
        OnPropertyChanged(nameof(CanMakePrimary));
        OnPropertyChanged(nameof(CanToggle));
        OnPropertyChanged(nameof(MirrorOf));
        OnPropertyChanged(nameof(IsMirror));
        OnPropertyChanged(nameof(SelectedMirror));
        ModeChanged();
    }
}
