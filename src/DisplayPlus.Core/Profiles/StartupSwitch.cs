using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;

namespace DisplayPlus.Core.Profiles;

/// <summary>
/// Rules for the profile Display+ switches to when it starts with Windows. Displays can take a
/// few seconds to turn up after signing in, like a TV waking up or a dock, so it waits for the
/// profile's displays for a while before switching anyway.
/// </summary>
public static class StartupSwitch
{
    /// <summary>How long to wait for the profile's displays before switching with what's there.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>How often to look again while waiting, or to try again after a failed switch.</summary>
    public static readonly TimeSpan RetryEvery = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The profile to switch to at startup: one is picked, it still exists, and Display+ starts
    /// with Windows. Null otherwise.
    /// </summary>
    public static Profile? Pick(AppSettings settings) =>
        settings.StartWithWindows && settings.StartupProfileId is { } id ? settings.FindProfile(id) : null;

    /// <summary>True once every display the profile turns on is connected, so it can switch in full.</summary>
    public static bool IsReady(Profile profile, DisplaySnapshot snapshot)
    {
        if (snapshot.Displays.Count == 0)
        {
            return false;
        }

        var plan = ProfilePlanner.Plan(profile, snapshot);
        return plan.CanApply && plan.Issues.All(i => i.Code != IssueCodes.DisplayMissing);
    }
}
