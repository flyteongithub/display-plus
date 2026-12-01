using DisplayPlus.Core.Models;

namespace DisplayPlus.Core.Planning;

/// <summary>Chooses a mode a display can actually do.</summary>
public static class ModePicker
{
    /// <summary>
    /// The wanted mode if the display has it. Otherwise the same resolution at the nearest refresh
    /// rate, otherwise the nearest resolution with the same shape. With no list to check against
    /// (a display that's off and has never been seen on), the wanted mode is passed through.
    /// </summary>
    public static DisplayMode Pick(DisplayMode wanted, IReadOnlyList<DisplayMode> available, out bool exact)
    {
        exact = true;
        if (available.Count == 0 || available.Contains(wanted))
        {
            return wanted;
        }

        exact = false;

        var sameResolution = available.Where(m => m.SameResolution(wanted)).ToList();
        if (sameResolution.Count > 0)
        {
            return sameResolution
                .OrderBy(m => Math.Abs(m.RefreshHz - wanted.RefreshHz))
                .ThenByDescending(m => m.RefreshHz)
                .First();
        }

        var wantedAspect = (double)wanted.Width / wanted.Height;
        var resolution = available
            .OrderBy(m => Math.Abs((double)m.Width / m.Height - wantedAspect) > 0.02 ? 1 : 0)
            .ThenBy(m => Math.Abs(m.Area - wanted.Area))
            .First();

        return available
            .Where(m => m.SameResolution(resolution))
            .OrderBy(m => Math.Abs(m.RefreshHz - wanted.RefreshHz))
            .ThenByDescending(m => m.RefreshHz)
            .First();
    }

    /// <summary>Native resolution at the fastest refresh rate the display has.</summary>
    public static DisplayMode? Best(DisplayInfo display)
    {
        var modes = display.Modes;
        if (modes.Count == 0)
        {
            return display.PreferredMode;
        }

        var native = display.PreferredMode is { } preferred && modes.Any(m => m.SameResolution(preferred))
            ? preferred
            : modes.Min();

        return modes.Where(m => m.SameResolution(native)).MaxBy(m => m.RefreshHz);
    }

    /// <summary>Distinct resolutions, biggest first.</summary>
    public static IReadOnlyList<DisplayMode> Resolutions(IEnumerable<DisplayMode> modes) =>
        modes.GroupBy(m => (m.Width, m.Height))
            .Select(g => g.MaxBy(m => m.RefreshHz))
            .Order()
            .ToList();

    /// <summary>Refresh rates for one resolution, fastest first.</summary>
    public static IReadOnlyList<int> RefreshRates(IEnumerable<DisplayMode> modes, int width, int height) =>
        modes.Where(m => m.Width == width && m.Height == height)
            .Select(m => m.RefreshHz)
            .Distinct()
            .OrderDescending()
            .ToList();
}
