using DisplayPlus.Core.Models;

namespace DisplayPlus.Core.Tests;

/// <summary>Pretend displays for tests.</summary>
internal static class TestDisplays
{
    public static readonly DisplayKey MonitorKey = new(@"\\?\DISPLAY#AOC2701#port1", "AOC", 0x2701, 1, "Q27G4SDR");
    public static readonly DisplayKey TvKey = new(@"\\?\DISPLAY#GSM5B09#port2", "GSM", 0x5B09, 1, "LG TV SSCR2");
    public static readonly DisplayKey SideKey = new(@"\\?\DISPLAY#AOC2367#port3", "AOC", 0x2367, 2, "2367");

    public static readonly IReadOnlyList<DisplayMode> MonitorModes =
    [
        new(2560, 1440, 360), new(2560, 1440, 240), new(2560, 1440, 144), new(2560, 1440, 60),
        new(1920, 1080, 240), new(1920, 1080, 60),
    ];

    public static readonly IReadOnlyList<DisplayMode> TvModes =
    [
        new(3840, 2160, 60), new(3840, 2160, 30), new(1920, 1080, 120), new(1920, 1080, 60),
    ];

    public static DisplayInfo Monitor(bool active = true, bool primary = true, int x = 0, int y = 0) => new()
    {
        Key = MonitorKey,
        Name = "AOC Q27G4SDR",
        Connector = ConnectorKind.DisplayPort,
        SystemId = "m",
        SourceKey = active ? "source-m" : null,
        IsActive = active,
        IsPrimary = active && primary,
        Position = active ? new PixelPoint(x, y) : default,
        CurrentMode = active ? new DisplayMode(2560, 1440, 360) : null,
        Modes = MonitorModes,
        PreferredMode = new DisplayMode(2560, 1440, 360),
        Scale = active ? new ScaleInfo(100, 100, [100, 125, 150, 175]) : null,
        Hdr = active ? new HdrInfo(true, false) : null,
    };

    public static DisplayInfo Tv(bool active = false, bool primary = false, int x = 2560, int y = 0, bool duplicatingMonitor = false) => new()
    {
        Key = TvKey,
        Name = "LG TV SSCR2",
        Connector = ConnectorKind.Hdmi,
        SystemId = "t",
        SourceKey = !active ? null : duplicatingMonitor ? "source-m" : "source-t",
        IsActive = active,
        IsPrimary = active && primary,
        Position = active ? new PixelPoint(x, y) : default,
        CurrentMode = active ? new DisplayMode(3840, 2160, 60) : null,
        Modes = active ? TvModes : [],
        PreferredMode = new DisplayMode(3840, 2160, 60),
        Scale = active ? new ScaleInfo(300, 300, [100, 125, 150, 175, 200, 225, 250, 300, 350]) : null,
        Hdr = active ? new HdrInfo(true, true) : null,
    };

    public static DisplayInfo Side(bool active = true, int x = -1920, int y = 0) => new()
    {
        Key = SideKey,
        Name = "AOC 2367",
        Connector = ConnectorKind.Hdmi,
        SystemId = "s",
        SourceKey = active ? "source-s" : null,
        IsActive = active,
        Position = active ? new PixelPoint(x, y) : default,
        CurrentMode = active ? new DisplayMode(1920, 1080, 60) : null,
        Modes = [new(1920, 1080, 60), new(1280, 720, 60)],
        PreferredMode = new DisplayMode(1920, 1080, 60),
    };

    public static DisplaySnapshot Snapshot(params DisplayInfo[] displays) => new(displays);
}
