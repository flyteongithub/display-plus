using DisplayPlus.Core.Models;

namespace DisplayPlus.Core.Matching;

/// <summary>
/// Works out which saved display is which connected display. Device paths are the best match,
/// but they change when a cable moves to another port, so it falls back to the EDID details
/// and then the monitor's name.
/// </summary>
public static class DisplayMatcher
{
    public const int SamePath = 100;
    public const int SameModelAndPort = 60;
    public const int SameModel = 40;
    public const int SameName = 20;

    public static int Score(DisplayKey saved, DisplayKey present)
    {
        if (saved.DevicePath.Length > 0 &&
            string.Equals(saved.DevicePath, present.DevicePath, StringComparison.OrdinalIgnoreCase))
        {
            return SamePath;
        }

        var sameModel = saved.Manufacturer.Length > 0 &&
            saved.Manufacturer == present.Manufacturer &&
            saved.ProductCode == present.ProductCode;

        if (sameModel)
        {
            return saved.ConnectorInstance == present.ConnectorInstance ? SameModelAndPort : SameModel;
        }

        if (saved.Name.Length > 0 && string.Equals(saved.Name, present.Name, StringComparison.OrdinalIgnoreCase))
        {
            return SameName;
        }

        return 0;
    }

    /// <summary>
    /// Pairs each saved key with at most one present key, best matches first. The result has one
    /// entry per saved key: the index into <paramref name="present"/>, or -1 when it isn't there.
    /// </summary>
    public static int[] Match(IReadOnlyList<DisplayKey> saved, IReadOnlyList<DisplayKey> present)
    {
        var result = Enumerable.Repeat(-1, saved.Count).ToArray();
        var taken = new bool[present.Count];

        var pairs = new List<(int Saved, int Present, int Score)>();
        for (var s = 0; s < saved.Count; s++)
        {
            for (var p = 0; p < present.Count; p++)
            {
                var score = Score(saved[s], present[p]);
                if (score > 0)
                {
                    pairs.Add((s, p, score));
                }
            }
        }

        // Greedy on score is enough here: people have a handful of displays, and exact path
        // matches always win before any weaker guess is made.
        foreach (var (s, p, _) in pairs.OrderByDescending(x => x.Score).ThenBy(x => x.Saved).ThenBy(x => x.Present))
        {
            if (result[s] == -1 && !taken[p])
            {
                result[s] = p;
                taken[p] = true;
            }
        }

        return result;
    }

    public static DisplayInfo? Find(DisplayKey saved, DisplaySnapshot snapshot)
    {
        var index = Match([saved], snapshot.Displays.Select(d => d.Key).ToList())[0];
        return index >= 0 ? snapshot.Displays[index] : null;
    }
}
