using DisplayPlus.Core.Hotkeys;
using DisplayPlus.Core.Models;

namespace DisplayPlus.Core.Profiles;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

/// <summary>Everything Display+ saves between runs.</summary>
public sealed class AppSettings
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    public List<Profile> Profiles { get; set; } = [];

    /// <summary>One shortcut that steps through every profile in order.</summary>
    public Hotkey? CycleHotkey { get; set; }

    public bool StartWithWindows { get; set; } = true;

    /// <summary>
    /// The profile to switch to when Display+ starts with Windows. Null leaves the displays the way
    /// Windows set them up.
    /// </summary>
    public Guid? StartupProfileId { get; set; }

    /// <summary>Show a small "Switched to TV" pop-up after a shortcut.</summary>
    public bool ShowSwitchOverlay { get; set; } = true;

    public AppTheme Theme { get; set; } = AppTheme.System;

    /// <summary>
    /// What each display could do last time it was on, by device path. Windows can't list the
    /// modes of a display that's turned off, so profiles use this to offer them anyway.
    /// </summary>
    public Dictionary<string, DisplayMemory> Displays { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public Guid? LastProfileId { get; set; }

    public Profile? FindProfile(Guid id) => Profiles.FirstOrDefault(p => p.Id == id);

    public Profile? FindProfile(string name) =>
        Profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? (Guid.TryParse(name, out var id) ? FindProfile(id) : null);
}

/// <summary>What Display+ remembers about a display from the last time it was on.</summary>
public sealed record DisplayMemory
{
    public string Name { get; init; } = "";

    public List<DisplayMode> Modes { get; init; } = [];

    public bool HdrSupported { get; init; }

    public List<int> ScaleOptions { get; init; } = [];

    public int RecommendedScale { get; init; }
}
