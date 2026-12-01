using DisplayPlus.Core.Matching;
using DisplayPlus.Core.Models;

namespace DisplayPlus.Core.Profiles;

/// <summary>
/// Picks the profile to switch to when displays are plugged in or unplugged. Only profiles
/// with AutoSwitch on count, and only if every display they use is connected. The one that
/// uses the most displays wins, so docking picks the desk profile over the laptop one; ties go
/// to whichever comes first in the list.
/// </summary>
public static class AutoSwitch
{
    public static Profile? Pick(IReadOnlyList<Profile> profiles, DisplaySnapshot snapshot)
    {
        var present = snapshot.Displays.Select(d => d.Key).ToList();
        Profile? best = null;
        var bestCount = 0;
        foreach (var profile in profiles.Where(p => p.AutoSwitch))
        {
            var enabled = profile.Enabled.Select(d => d.Display).ToList();
            if (enabled.Count == 0)
            {
                continue;
            }

            var match = DisplayMatcher.Match(enabled, present);
            if (match.Any(m => m < 0))
            {
                continue;
            }

            if (enabled.Count > bestCount)
            {
                best = profile;
                bestCount = enabled.Count;
            }
        }

        return best;
    }

    /// <summary>A fingerprint of which displays are plugged in, on or off.</summary>
    public static string Connected(DisplaySnapshot snapshot) =>
        string.Join("|", snapshot.Displays.Select(d => d.Key.DevicePath.ToUpperInvariant()).Order());
}
