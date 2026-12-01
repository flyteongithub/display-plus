using DisplayPlus.Core.Hotkeys;
using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;

namespace DisplayPlus.Core.Profiles;

/// <summary>Makes profiles from what's connected.</summary>
public static class ProfileFactory
{
    /// <summary>A profile that recreates the current setup exactly.</summary>
    public static Profile Capture(DisplaySnapshot snapshot, string name, ProfileIcon? icon = null) => new()
    {
        Name = name,
        Icon = icon ?? GuessIcon(snapshot.Active.ToList()),
        Displays = snapshot.Displays.Select(d => CaptureDisplay(d, snapshot)).ToList(),
    };

    public static ProfileDisplay CaptureDisplay(DisplayInfo display, DisplaySnapshot snapshot)
    {
        if (!display.IsActive)
        {
            return new ProfileDisplay { Display = display.Key, Enabled = false };
        }

        var mirrorOf = snapshot.MirrorSourceOf(display);
        return new ProfileDisplay
        {
            Display = display.Key,
            Enabled = true,
            Primary = display.IsPrimary && mirrorOf is null,
            Mode = display.CurrentMode,
            Rotation = display.Rotation,
            Position = display.Position,
            ScalePercent = mirrorOf is null ? display.Scale?.CurrentPercent : null,
            Hdr = display.Hdr is { Supported: true } hdr ? hdr.Enabled : null,
            MirrorOf = mirrorOf?.Key,
        };
    }

    /// <summary>
    /// Ready-made profiles for a first run: one per display on its own, plus everything on.
    /// With a monitor and a TV that's "Monitor", "TV" and "Both" on Ctrl+Alt+1, 2 and 3.
    /// </summary>
    public static List<Profile> Starters(DisplaySnapshot snapshot)
    {
        var displays = snapshot.Displays.Take(4).ToList();
        if (displays.Count < 2)
        {
            return [];
        }

        var profiles = new List<Profile>();
        var key = '1';
        foreach (var display in displays)
        {
            profiles.Add(new Profile
            {
                Name = ShortName(display, displays),
                Icon = IconFor(display),
                Hotkey = new Hotkey(HotkeyModifiers.Control | HotkeyModifiers.Alt, key++),
                Displays = displays.Select(d => Solo(d, d == display)).ToList(),
            });
        }

        // Everything on: active displays keep their spots, the rest line up on the right.
        var placed = displays.Where(d => d.IsActive).Select(d => d.Bounds).ToList();
        var all = new List<ProfileDisplay>();
        foreach (var display in displays)
        {
            var mode = display.CurrentMode ?? ModePicker.Best(display);
            PixelPoint? position = display.IsActive ? display.Position : null;
            if (position is null && mode is { } m)
            {
                var spot = LayoutMath.RightOf(placed, m.Width, m.Height);
                placed.Add(spot);
                position = spot.Position;
            }

            all.Add(new ProfileDisplay
            {
                Display = display.Key,
                Enabled = true,
                Primary = display.IsPrimary || (snapshot.Primary is null && display == displays[0]),
                Mode = mode,
                Rotation = display.IsActive ? display.Rotation : Rotation.None,
                Position = position,
            });
        }

        profiles.Add(new Profile
        {
            Name = displays.Count == 2 ? "Both" : "All displays",
            Icon = ProfileIcon.Both,
            Hotkey = new Hotkey(HotkeyModifiers.Control | HotkeyModifiers.Alt, key++),
            Displays = all,
        });

        // With two displays, the same picture on both, like Win+P's Duplicate. The main display
        // (or the first one) is the one that's copied.
        if (displays.Count == 2)
        {
            var main = displays.FirstOrDefault(d => d.IsPrimary) ?? displays[0];
            var copy = displays.First(d => d != main);
            profiles.Add(new Profile
            {
                Name = "Duplicate",
                Icon = ProfileIcon.Projector,
                Hotkey = new Hotkey(HotkeyModifiers.Control | HotkeyModifiers.Alt, key),
                Displays =
                [
                    new ProfileDisplay
                    {
                        Display = main.Key,
                        Enabled = true,
                        Primary = true,
                        Mode = main.CurrentMode ?? ModePicker.Best(main),
                        Rotation = main.IsActive ? main.Rotation : Rotation.None,
                        Position = PixelPoint.Origin,
                    },
                    new ProfileDisplay { Display = copy.Key, Enabled = true, MirrorOf = main.Key },
                ],
            });
        }

        return profiles;
    }

    public static ProfileIcon IconFor(DisplayInfo display) =>
        display.LooksLikeTv ? ProfileIcon.Tv
        : display.Connector == ConnectorKind.Internal ? ProfileIcon.Laptop
        : ProfileIcon.Monitor;

    private static ProfileIcon GuessIcon(List<DisplayInfo> active) =>
        active.Count > 1 ? ProfileIcon.Both : active.Count == 1 ? IconFor(active[0]) : ProfileIcon.Monitor;

    private static ProfileDisplay Solo(DisplayInfo display, bool on) => on
        ? new ProfileDisplay
        {
            Display = display.Key,
            Enabled = true,
            Primary = true,
            Mode = display.CurrentMode ?? ModePicker.Best(display),
            Rotation = display.IsActive ? display.Rotation : Rotation.None,
            Position = PixelPoint.Origin,
        }
        : new ProfileDisplay { Display = display.Key, Enabled = false };

    /// <summary>"TV" or "Monitor" when that's unambiguous, otherwise the display's own name.</summary>
    private static string ShortName(DisplayInfo display, List<DisplayInfo> all)
    {
        var icon = IconFor(display);
        var unique = all.Count(d => IconFor(d) == icon) == 1;
        if (unique)
        {
            return icon switch
            {
                ProfileIcon.Tv => "TV",
                ProfileIcon.Laptop => "Laptop screen",
                _ => "Monitor",
            };
        }

        return display.Name;
    }
}
