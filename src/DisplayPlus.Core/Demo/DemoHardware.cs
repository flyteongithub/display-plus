using DisplayPlus.Core.Ddc;
using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;

namespace DisplayPlus.Core.Demo;

/// <summary>
/// Pretend hardware: a 1440p gaming monitor on DisplayPort and a 4K TV on HDMI. Used for
/// screenshots, "--demo" mode and tests. Applying a plan really changes its state.
/// </summary>
public sealed class DemoHardware : IDisplaySystem, IAudioSystem, IMonitorControl
{
    public static readonly DisplayKey MonitorKey = new(
        @"\\?\DISPLAY#AOC2701#5&1a2b3c4d&0&UID4352#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}",
        "AOC",
        0x2701,
        1,
        "Q27G4SDR");

    public static readonly DisplayKey TvKey = new(
        @"\\?\DISPLAY#GSM5B09#5&1a2b3c4d&0&UID4357#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}",
        "GSM",
        0x5B09,
        1,
        "LG TV SSCR2");

    private const string SpeakersId = "{0.0.0.00000000}.{demo-speakers}";
    private const string TvAudioId = "{0.0.0.00000000}.{demo-lg-tv}";
    private const string HeadsetId = "{0.0.0.00000000}.{demo-headset}";

    private readonly object _lock = new();
    private readonly Dictionary<string, State> _state;
    private string _defaultAudio = SpeakersId;
    private uint _brightness = 70;
    private uint _contrast = 50;
    private int _input = 0x0F;

    public DemoHardware(bool tvOn = false)
    {
        _state = new Dictionary<string, State>
        {
            [MonitorKey.DevicePath] = new State
            {
                Active = true,
                Primary = true,
                Mode = new DisplayMode(2560, 1440, 360),
                Position = PixelPoint.Origin,
                Scale = 100,
                Hdr = false,
            },
            [TvKey.DevicePath] = new State
            {
                Active = tvOn,
                Mode = new DisplayMode(3840, 2160, 60),
                Position = new PixelPoint(2560, 0),
                Scale = 300,
                Hdr = true,
            },
        };
    }

    /// <summary>
    /// Fills in what a real install would have learned the first time the TV was on, so the
    /// pretend TV offers all its modes while it's off.
    /// </summary>
    public void Teach(IDictionary<string, Profiles.DisplayMemory> memory)
    {
        lock (_lock)
        {
            var wasOn = _state[TvKey.DevicePath].Active;
            _state[TvKey.DevicePath].Active = true;
            var tv = Tv();
            _state[TvKey.DevicePath].Active = wasOn;
            memory[TvKey.DevicePath] = new Profiles.DisplayMemory
            {
                Name = tv.Name,
                Modes = tv.Modes.ToList(),
                HdrSupported = true,
                ScaleOptions = tv.Scale!.Available.ToList(),
                RecommendedScale = tv.Scale.RecommendedPercent,
            };
        }
    }

    public Task<DisplaySnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            return Task.FromResult(new DisplaySnapshot([Monitor(), Tv()]));
        }
    }

    public Task<ApplyResult> ApplyAsync(ApplyPlan plan, CancellationToken cancellationToken = default)
    {
        if (!plan.CanApply)
        {
            return Task.FromResult(ApplyResult.Failed(plan.FirstProblem ?? "Can't apply that."));
        }

        lock (_lock)
        {
            var changed = plan.GroupsDiffer();
            foreach (var target in plan.Targets)
            {
                if (!_state.TryGetValue(target.Display.Key.DevicePath, out var state))
                {
                    continue;
                }

                changed |= target.ChangesAnything(target.Display);
                state.Active = target.Enabled;
                state.Primary = target.Primary;
                state.MirrorOf = target.Enabled ? target.MirrorOf?.Key.DevicePath : null;
                if (target.Enabled)
                {
                    state.Mode = target.Mode ?? state.Mode;
                    state.Rotation = target.Rotation;
                    state.Position = target.Position;
                    state.Scale = target.ScalePercent ?? state.Scale;
                    state.Hdr = target.Hdr ?? state.Hdr;
                }
            }

            if (!_state[TvKey.DevicePath].Active && _defaultAudio == TvAudioId)
            {
                _defaultAudio = SpeakersId;
            }

            return Task.FromResult(new ApplyResult(true, changed, []));
        }
    }

    public IReadOnlyList<AudioDevice> GetOutputs()
    {
        lock (_lock)
        {
            var list = new List<AudioDevice>
            {
                new(SpeakersId, "Speakers (Realtek(R) Audio)", _defaultAudio == SpeakersId),
                new(HeadsetId, "Headphones (USB Audio)", _defaultAudio == HeadsetId),
            };

            // A TV's HDMI sound only exists while the TV is part of the desktop.
            if (_state[TvKey.DevicePath].Active)
            {
                list.Insert(1, new(TvAudioId, "LG TV SSCR2 (AMD High Definition Audio Device)", _defaultAudio == TvAudioId));
            }

            return list;
        }
    }

    public bool SetDefault(string deviceId)
    {
        lock (_lock)
        {
            if (GetOutputs().All(d => d.Id != deviceId))
            {
                return false;
            }

            _defaultAudio = deviceId;
            return true;
        }
    }

    public Task<MonitorControls?> ReadAsync(DisplayInfo display, CancellationToken cancellationToken = default)
    {
        // Like most TVs, the pretend TV doesn't answer DDC/CI.
        if (display.Key != MonitorKey || !display.IsActive)
        {
            return Task.FromResult<MonitorControls?>(null);
        }

        lock (_lock)
        {
            return Task.FromResult<MonitorControls?>(new MonitorControls(
                new VcpValue(_brightness, 100),
                new VcpValue(_contrast, 100),
                _input,
                [0x0F, 0x11, 0x12]));
        }
    }

    public Task<bool> SetAsync(DisplayInfo display, byte code, uint value, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            switch (code)
            {
                case VcpCode.Brightness:
                    _brightness = value;
                    break;
                case VcpCode.Contrast:
                    _contrast = value;
                    break;
                case VcpCode.InputSource:
                    _input = (int)value;
                    break;
                default:
                    return Task.FromResult(false);
            }

            return Task.FromResult(true);
        }
    }

    private DisplayInfo Monitor()
    {
        var s = _state[MonitorKey.DevicePath];
        var modes = new List<DisplayMode>();
        foreach (var hz in new[] { 360, 240, 165, 144, 120, 100, 60 })
        {
            modes.Add(new DisplayMode(2560, 1440, hz));
        }

        foreach (var hz in new[] { 240, 144, 120, 60 })
        {
            modes.Add(new DisplayMode(1920, 1080, hz));
        }

        modes.Add(new DisplayMode(1280, 720, 60));

        return new DisplayInfo
        {
            Key = MonitorKey,
            Name = "AOC Q27G4SDR",
            Connector = ConnectorKind.DisplayPort,
            SystemId = "demo:1",
            SourceName = s.Active ? (s.MirrorOf is null ? @"\\.\DISPLAY1" : @"\\.\DISPLAY2") : null,
            SourceKey = SourceKeyOf(MonitorKey.DevicePath, s),
            IsActive = s.Active,
            IsPrimary = s.Active && s.Primary && s.MirrorOf is null,
            Position = !s.Active ? default : s.MirrorOf is { } m ? _state[m].Position : s.Position,
            CurrentMode = s.Active ? s.Mode : null,
            Rotation = s.Active ? s.Rotation : Rotation.None,
            Modes = modes.Order().ToList(),
            PreferredMode = new DisplayMode(2560, 1440, 360),
            Scale = s.Active ? new ScaleInfo(s.Scale, 100, [100, 125, 150, 175]) : null,
            Hdr = s.Active ? new HdrInfo(true, s.Hdr) : null,
        };
    }

    private DisplayInfo Tv()
    {
        var s = _state[TvKey.DevicePath];
        var modes = new List<DisplayMode>();
        foreach (var hz in new[] { 60, 50, 30, 25, 24 })
        {
            modes.Add(new DisplayMode(3840, 2160, hz));
        }

        foreach (var hz in new[] { 120, 60, 50 })
        {
            modes.Add(new DisplayMode(1920, 1080, hz));
        }

        modes.Add(new DisplayMode(2560, 1440, 60));
        modes.Add(new DisplayMode(1280, 720, 60));

        return new DisplayInfo
        {
            Key = TvKey,
            Name = "LG TV SSCR2",
            Connector = ConnectorKind.Hdmi,
            SystemId = "demo:2",
            SourceName = s.Active ? (s.MirrorOf is null ? @"\\.\DISPLAY2" : @"\\.\DISPLAY1") : null,
            SourceKey = SourceKeyOf(TvKey.DevicePath, s),
            IsActive = s.Active,
            IsPrimary = s.Active && s.Primary && s.MirrorOf is null,
            Position = !s.Active ? default : s.MirrorOf is { } m ? _state[m].Position : s.Position,
            CurrentMode = s.Active ? s.Mode : null,
            Rotation = s.Active ? s.Rotation : Rotation.None,

            // Windows can't list modes for a display that's off. The app fills them in from memory.
            Modes = s.Active ? modes.Order().ToList() : [],
            PreferredMode = new DisplayMode(3840, 2160, 60),
            Scale = s.Active ? new ScaleInfo(s.Scale, 300, [100, 125, 150, 175, 200, 225, 250, 300, 350]) : null,
            Hdr = s.Active ? new HdrInfo(true, s.Hdr) : null,
        };
    }

    private sealed class State
    {
        public bool Active { get; set; }

        public bool Primary { get; set; }

        public DisplayMode Mode { get; set; }

        public Rotation Rotation { get; set; }

        public PixelPoint Position { get; set; }

        public int Scale { get; set; }

        public bool Hdr { get; set; }

        public string? MirrorOf { get; set; }
    }

    private string? SourceKeyOf(string devicePath, State state) =>
        !state.Active ? null : state.MirrorOf is { } main ? $"demo-source:{main}" : $"demo-source:{devicePath}";
}
