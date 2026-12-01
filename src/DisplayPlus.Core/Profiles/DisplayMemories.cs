using DisplayPlus.Core.Models;

namespace DisplayPlus.Core.Profiles;

/// <summary>
/// Windows only lists modes, HDR support and scaling options for displays that are on. This
/// remembers them while a display is on and fills them back in when it's off, so a TV that's
/// off can still be set up in a profile.
/// </summary>
public static class DisplayMemories
{
    /// <summary>Updates <paramref name="memory"/> from active displays and fills in inactive ones.</summary>
    public static DisplaySnapshot Apply(DisplaySnapshot snapshot, IDictionary<string, DisplayMemory> memory, out bool memoryChanged)
    {
        memoryChanged = false;
        var displays = new List<DisplayInfo>(snapshot.Displays.Count);

        foreach (var display in snapshot.Displays)
        {
            var path = display.Key.DevicePath;
            memory.TryGetValue(path, out var known);

            if (display.IsActive && display.Modes.Count > 0)
            {
                var fresh = new DisplayMemory
                {
                    Name = display.Name,
                    Modes = display.Modes.ToList(),
                    HdrSupported = display.Hdr?.Supported ?? known?.HdrSupported ?? false,
                    ScaleOptions = display.Scale?.Available.ToList() ?? known?.ScaleOptions ?? [],
                    RecommendedScale = display.Scale?.RecommendedPercent ?? known?.RecommendedScale ?? 0,
                };

                if (known is null || !SameAs(known, fresh))
                {
                    memory[path] = fresh;
                    memoryChanged = true;
                }

                displays.Add(display);
                continue;
            }

            if (!display.IsActive && known is not null)
            {
                var modes = display.Modes.Count > 0 ? display.Modes : known.Modes;
                if (display.PreferredMode is { } preferred && !modes.Contains(preferred))
                {
                    modes = modes.Append(preferred).Order().ToList();
                }

                displays.Add(display with
                {
                    Modes = modes,
                    ModesFromMemory = display.Modes.Count == 0,
                    Hdr = display.Hdr ?? (known.HdrSupported ? new HdrInfo(true, false) : null),
                    Scale = display.Scale ?? (known.ScaleOptions.Count > 0
                        ? new ScaleInfo(known.RecommendedScale, known.RecommendedScale, known.ScaleOptions)
                        : null),
                });
                continue;
            }

            if (!display.IsActive && display.Modes.Count == 0 && display.PreferredMode is { } native)
            {
                displays.Add(display with { Modes = [native], ModesFromMemory = true });
                continue;
            }

            displays.Add(display);
        }

        return new DisplaySnapshot(displays);
    }

    private static bool SameAs(DisplayMemory a, DisplayMemory b) =>
        a.Name == b.Name &&
        a.HdrSupported == b.HdrSupported &&
        a.RecommendedScale == b.RecommendedScale &&
        a.Modes.SequenceEqual(b.Modes) &&
        a.ScaleOptions.SequenceEqual(b.ScaleOptions);
}
