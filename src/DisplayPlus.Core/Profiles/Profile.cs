using DisplayPlus.Core.Hotkeys;
using DisplayPlus.Core.Models;

namespace DisplayPlus.Core.Profiles;

public enum ProfileIcon
{
    Monitor,
    Tv,
    Both,
    Laptop,
    Game,
    Film,
    Work,
    Moon,
    Star,
}

/// <summary>A saved display setup you can switch to in one go.</summary>
public sealed record Profile
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name { get; init; } = "New profile";

    public ProfileIcon Icon { get; init; } = ProfileIcon.Monitor;

    public Hotkey? Hotkey { get; init; }

    /// <summary>Sound output to switch to. Null leaves sound alone.</summary>
    public AudioTarget? Audio { get; init; }

    public IReadOnlyList<ProfileDisplay> Displays { get; init; } = [];

    public IEnumerable<ProfileDisplay> Enabled => Displays.Where(d => d.Enabled);
}

/// <summary>
/// What one display should look like in a profile. A null setting means "leave it as it is".
/// </summary>
public sealed record ProfileDisplay
{
    public required DisplayKey Display { get; init; }

    public bool Enabled { get; init; }

    public bool Primary { get; init; }

    public DisplayMode? Mode { get; init; }

    public Rotation? Rotation { get; init; }

    /// <summary>Top-left corner on the desktop, relative to the other displays in the profile.</summary>
    public PixelPoint? Position { get; init; }

    public int? ScalePercent { get; init; }

    public bool? Hdr { get; init; }

    public string Name => Display.Name;
}
