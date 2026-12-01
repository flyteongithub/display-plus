namespace DisplayPlus.Core.Models;

/// <summary>
/// Who a display is, in a way that survives reboots and driver updates.
/// </summary>
/// <param name="DevicePath">
/// Windows' path for the monitor on its port, e.g. <c>\\?\DISPLAY#GSM5B09#...</c>. The strongest
/// match, but it changes if the cable moves to another port.
/// </param>
/// <param name="Manufacturer">Three letter PnP ID from the EDID, e.g. GSM for LG or AOC for AOC.</param>
/// <param name="ProductCode">Product code from the EDID.</param>
/// <param name="ConnectorInstance">Which connector of that type on the graphics card.</param>
/// <param name="Name">The monitor's own name from its EDID, e.g. "LG TV SSCR2".</param>
public sealed record DisplayKey(
    string DevicePath,
    string Manufacturer,
    int ProductCode,
    int ConnectorInstance,
    string Name)
{
    public override string ToString() => string.IsNullOrEmpty(Name) ? DevicePath : Name;
}

public enum ConnectorKind
{
    Other,
    Hdmi,
    DisplayPort,
    UsbC,
    Dvi,
    Vga,
    Internal,
    Wireless,
    Virtual,
}

public static class ConnectorKindExtensions
{
    public static string DisplayName(this ConnectorKind kind) => kind switch
    {
        ConnectorKind.Hdmi => "HDMI",
        ConnectorKind.DisplayPort => "DisplayPort",
        ConnectorKind.UsbC => "USB-C",
        ConnectorKind.Dvi => "DVI",
        ConnectorKind.Vga => "VGA",
        ConnectorKind.Internal => "Built-in",
        ConnectorKind.Wireless => "Wireless",
        ConnectorKind.Virtual => "Virtual",
        _ => "Display",
    };
}

/// <summary>Windows display scaling for one display, as percentages.</summary>
public sealed record ScaleInfo(int CurrentPercent, int RecommendedPercent, IReadOnlyList<int> Available);

/// <summary>Whether a display can do HDR and whether it's on.</summary>
public sealed record HdrInfo(bool Supported, bool Enabled);

/// <summary>One display Windows knows about, connected right now.</summary>
public sealed record DisplayInfo
{
    public required DisplayKey Key { get; init; }

    /// <summary>The name to show people.</summary>
    public required string Name { get; init; }

    public ConnectorKind Connector { get; init; }

    /// <summary>Opaque handle the Windows layer uses to find this display again. Not saved.</summary>
    public string SystemId { get; init; } = "";

    /// <summary>GDI name like \\.\DISPLAY1 while the display is on.</summary>
    public string? SourceName { get; init; }

    /// <summary>
    /// Opaque name of the picture the display shows while on. Displays with the same key are
    /// duplicating each other.
    /// </summary>
    public string? SourceKey { get; init; }

    /// <summary>Part of the desktop (on), as opposed to connected but turned off.</summary>
    public bool IsActive { get; init; }

    public bool IsPrimary { get; init; }

    public PixelPoint Position { get; init; }

    /// <summary>Resolution and refresh rate while on. Null when off.</summary>
    public DisplayMode? CurrentMode { get; init; }

    public Rotation Rotation { get; init; }

    /// <summary>Every mode the display supports, biggest first. Can be empty for a display that's off.</summary>
    public IReadOnlyList<DisplayMode> Modes { get; init; } = [];

    /// <summary>The display's native mode, from its EDID. Known even while it's off.</summary>
    public DisplayMode? PreferredMode { get; init; }

    public ScaleInfo? Scale { get; init; }

    public HdrInfo? Hdr { get; init; }

    /// <summary>True when <see cref="Modes"/> came from what Display+ remembered, not from Windows.</summary>
    public bool ModesFromMemory { get; init; }

    /// <summary>Where it sits on the desktop. Empty when off.</summary>
    public PixelRect Bounds
    {
        get
        {
            if (!IsActive || CurrentMode is not { } mode)
            {
                return default;
            }

            var (w, h) = mode.SizeFor(Rotation);
            return new PixelRect(Position.X, Position.Y, w, h);
        }
    }

    public bool LooksLikeTv =>
        Name.Contains("TV", StringComparison.OrdinalIgnoreCase) ||
        (PreferredMode is { Width: >= 3840 } && Connector == ConnectorKind.Hdmi && Scale?.RecommendedPercent >= 250);

    public override string ToString() => Name;
}

/// <summary>Every connected display at one moment.</summary>
public sealed record DisplaySnapshot(IReadOnlyList<DisplayInfo> Displays)
{
    public static readonly DisplaySnapshot Empty = new([]);

    public IEnumerable<DisplayInfo> Active => Displays.Where(d => d.IsActive);

    public DisplayInfo? Primary => Displays.FirstOrDefault(d => d.IsPrimary);

    public DisplayInfo? Find(string devicePath) =>
        Displays.FirstOrDefault(d => string.Equals(d.Key.DevicePath, devicePath, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Displays that are on, grouped by the picture they show. A display on its own is a group of
    /// one. In a group of duplicates the main member comes first: the main display if it's in the
    /// group, otherwise the first in the list.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<DisplayInfo>> Groups =>
        Active.GroupBy(d => d.SourceKey ?? d.SystemId)
            .Select(g => (IReadOnlyList<DisplayInfo>)g.OrderByDescending(d => d.IsPrimary).ToList())
            .ToList();

    /// <summary>The display this one is duplicating, or null if it has its own picture.</summary>
    public DisplayInfo? MirrorSourceOf(DisplayInfo display)
    {
        if (!display.IsActive)
        {
            return null;
        }

        var group = Groups.FirstOrDefault(g => g.Contains(display));
        return group is { Count: > 1 } && group[0] != display ? group[0] : null;
    }
}
