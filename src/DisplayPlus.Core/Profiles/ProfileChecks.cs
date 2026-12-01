using DisplayPlus.Core.Hotkeys;
using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;

namespace DisplayPlus.Core.Profiles;

/// <summary>Questions the UI asks about profiles.</summary>
public static class ProfileChecks
{
    /// <summary>True when the displays already look like this profile.</summary>
    public static bool IsActive(Profile profile, DisplaySnapshot snapshot)
    {
        if (snapshot.Displays.Count == 0)
        {
            return false;
        }

        var plan = ProfilePlanner.Plan(profile, snapshot);
        return plan.CanApply &&
            plan.Issues.All(i => i.Code != IssueCodes.DisplayMissing) &&
            plan.IsAlreadyApplied;
    }

    /// <summary>
    /// A shortcut used twice, by two profiles or a profile and the "next profile" shortcut.
    /// Returns the name of whatever else already uses it, or null.
    /// </summary>
    public static string? HotkeyClash(AppSettings settings, Hotkey hotkey, Guid? exceptProfile, bool exceptCycle = false)
    {
        if (!exceptCycle && settings.CycleHotkey == hotkey)
        {
            return "Next profile";
        }

        return settings.Profiles
            .FirstOrDefault(p => p.Id != exceptProfile && p.Hotkey == hotkey)
            ?.Name;
    }

    /// <summary>The profile after <paramref name="current"/>, wrapping round. Null with no profiles.</summary>
    public static Profile? Next(IReadOnlyList<Profile> profiles, Guid? current)
    {
        if (profiles.Count == 0)
        {
            return null;
        }

        var index = current is { } id ? profiles.ToList().FindIndex(p => p.Id == id) : -1;
        return profiles[(index + 1) % profiles.Count];
    }

    /// <summary>A name not already taken, like "TV 2".</summary>
    public static string UniqueName(IEnumerable<Profile> profiles, string wanted)
    {
        var taken = profiles.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(wanted))
        {
            return wanted;
        }

        for (var i = 2; ; i++)
        {
            var name = $"{wanted} {i}";
            if (!taken.Contains(name))
            {
                return name;
            }
        }
    }
}
