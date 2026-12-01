using DisplayPlus.Core.Models;

namespace DisplayPlus.Core.Planning;

/// <summary>
/// Windows stores per-display scaling as a number of steps away from the recommended value,
/// on this fixed ladder. 100% is always the bottom step.
/// </summary>
public static class ScalingMath
{
    public static readonly IReadOnlyList<int> Steps = [100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500];

    /// <summary>
    /// Turns Windows' relative numbers (min, current and max steps from recommended) into
    /// percentages. Min is how many steps recommended sits above 100%, as a negative number.
    /// </summary>
    public static ScaleInfo? FromRelative(int minRelative, int currentRelative, int maxRelative)
    {
        var recommended = Math.Abs(minRelative);
        var current = recommended + currentRelative;
        var max = recommended + maxRelative;
        if (recommended >= Steps.Count || current < 0 || current >= Steps.Count || max < 0)
        {
            return null;
        }

        max = Math.Min(max, Steps.Count - 1);
        return new ScaleInfo(Steps[current], Steps[recommended], Steps.Take(max + 1).ToList());
    }

    /// <summary>The relative value to hand Windows for a percentage. Null if it's not on the ladder.</summary>
    public static int? ToRelative(int percent, int recommendedPercent)
    {
        var target = IndexOf(percent);
        var recommended = IndexOf(recommendedPercent);
        return target < 0 || recommended < 0 ? null : target - recommended;
    }

    /// <summary>The closest allowed value.</summary>
    public static int Nearest(int percent, IReadOnlyList<int> available) =>
        available.Count == 0 ? percent : available.MinBy(p => Math.Abs(p - percent));

    private static int IndexOf(int percent)
    {
        for (var i = 0; i < Steps.Count; i++)
        {
            if (Steps[i] == percent)
            {
                return i;
            }
        }

        return -1;
    }
}
